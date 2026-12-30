using System;
using System.Collections.Generic;
using Submarine.Loot;
using Submarine.Online;
using Submarine.Piloting;
using Unity.Netcode;
using Unity.Profiling;
using UnityEngine;

namespace Submarine.World
{
    /// <summary>
    /// El mapa de la partida. Por la red solo viaja su semilla: cada equipo lo genera entero, de una vez,
    /// y comprueba que le ha salido el mismo que al anfitrión.
    /// </summary>
    public sealed class WorldMap : NetworkBehaviour
    {
        const int LootTask = 201;

        // Metros. Lo que ocupa un alga o una concha, a esa altura para no contar el suelo.
        const float ForageRadius = 0.5f;
        const float ForageHeight = 0.7f;

        const string SolidLayer = "World";

        static readonly ProfilerMarker GenerateMarker = new ProfilerMarker("World.Map");

        [SerializeField] WorldSettings settings;
        [SerializeField] WorldTerrain terrain;
        [SerializeField] Dressing dressing;
        [SerializeField] WorldInteriors interiors;
        [SerializeField] Radar radar;

        [Tooltip("El de la escena: está en el mismo sitio en todos los mapas, con todo su botín.")]
        [SerializeField] Place initialWreck;

        [Tooltip("El haz de cada brecha, a su altura. El mapa los coloca en horizontal.")]
        [SerializeField] Transform[] breachBeams;

        readonly NetworkVariable<MapId> shared = new NetworkVariable<MapId>();

        // Por capas, en el orden de su tabla. Entre mapas solo cambian de sitio, y de las variantes de cada uno se ve la que toca.
        readonly List<Place> places = new List<Place>();
        readonly List<Place[]> variants = new List<Place[]>();

        /// <summary>Hay otro mapa, ya entero.</summary>
        public event Action Changed;

        public WorldTerrain Terrain => terrain;
        public WorldInteriors Interiors => interiors;

        /// <summary>Null hasta el primer mapa.</summary>
        public WorldPlan Plan { get; private set; }

        /// <summary>Las algas y las conchas del mapa, sin identificadores. Las reparte el anfitrión en cada inmersión: null en los clientes.</summary>
        public IReadOnlyList<LootEntry> ForagePoints { get; private set; }

        /// <summary>Resume el mapa entero: dos equipos con la misma cifra tienen el mismo.</summary>
        public int Check { get; private set; }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                shared.OnValueChanged += OnSharedChanged;
                if (shared.Value.Seed != 0)
                {
                    GenerateShared(shared.Value);
                }
            }
        }

        public override void OnNetworkDespawn() => shared.OnValueChanged -= OnSharedChanged;

        void OnSharedChanged(MapId previous, MapId current) => GenerateShared(current);

        void GenerateShared(MapId map)
        {
            Generate(map.Seed);
            if (Check != map.Check)
            {
                Debug.LogError($"El mapa {map.Seed} no coincide: aquí {Check}, en el anfitrión {map.Check}");
                RejectRpc();
            }
        }

        // Nadie juega en un terreno distinto del que tiene el anfitrión.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void RejectRpc(RpcParams rpcParams = default)
        {
            NetworkManager.DisconnectClient(rpcParams.Receive.SenderClientId, OnlineErrorMapper.DifferentMapReason);
        }

        /// <summary>En este equipo, y de una vez: al volver, todo está en su sitio.</summary>
        public void Generate(int seed)
        {
            using var _ = GenerateMarker.Auto();
            var start = Time.realtimeSinceStartupAsDouble;
            Plan = WorldPlanner.Create(seed, settings);
            terrain.Generate(Plan);
            dressing.Generate(Plan, terrain);
            MovePlaces();
            interiors.Generate(Plan, places);
            for (var i = 0; i < breachBeams.Length; i++)
            {
                var breach = Plan.Breaches[i];
                breachBeams[i].position = new Vector3(breach.X, breachBeams[i].position.y, breach.Z);
            }

            Physics.SyncTransforms();
            Check = ComputeCheck(Plan, terrain.Heights, dressing, interiors.Maps);
            radar.SetTargets(ListTargets(Plan));

            // Con todo lo sólido en su sitio y las dos capas encendidas. Los clientes no las reparten.
            if (!IsSpawned || IsServer)
            {
                ForagePoints = ForagePlanner.Create(Plan, settings, terrain.Heights, CreateLoot(), IsFree);
            }

            Changed?.Invoke();
            Debug.Log($"[Mapa] semilla={seed} comprobacion={Check} ms={(Time.realtimeSinceStartupAsDouble - start) * 1000.0:F0}");
        }

        static bool IsFree(Vector3 ground)
        {
            return !Physics.CheckSphere(ground + Vector3.up * ForageHeight, ForageRadius, LayerMask.GetMask(SolidLayer),
                QueryTriggerInteraction.Ignore);
        }

        /// <summary>Solo en el anfitrión. Los demás generan el que tiene ahora.</summary>
        public void Publish() => shared.Value = new MapId { Seed = Plan.Seed, Check = Check };

        /// <summary>Solo en el anfitrión. Todo el botín del mapa, sin identificadores.</summary>
        public List<LootEntry> CreateLoot() => 
            CreateLoot(Plan, terrain.Heights, places, interiors.ByPlace, initialWreck);

        /// <param name="places">Los de cada capa, en el orden de su tabla.</param>
        /// <param name="interiors">Uno por lugar. Null donde no hay.</param>
        public static List<LootEntry> CreateLoot(WorldPlan plan, WorldHeights heights, IReadOnlyList<Place> places,
            IReadOnlyList<Interior> interiors, Place initialWreck)
        {
            var loot = new List<LootEntry>();
            for (var item = 0; item < initialWreck.ItemCount; item++)
            {
                foreach (var point in initialWreck.GetPoints(item))
                {
                    loot.Add(CreateEntry(item, point.position));
                }
            }

            var random = new WorldRandom(WorldRandom.Hash(plan.NoiseSeed, LootTask));
            var index = 0;
            for (var layer = 0; layer < plan.Layers.Length; layer++)
            {
                for (var i = 0; i < plan.Layers[layer].Places.Count; i++, index++)
                {
                    var type = plan.Layers[layer].Settings.Places[i];
                    if (interiors[index] != null)
                    {
                        loot.AddRange(CreateInteriorLoot(random, interiors[index], type));
                        continue;
                    }

                    var ground = (float)plan.Layers[layer].Places[i].Height;
                    AddLoot(loot, random, places[index], type, OnGround);

                    // Fuera de lo construido, el suelo sube y baja un poco.
                    Vector3 OnGround(Vector3 point) => point + Vector3.up * (heights.Height(layer, point.x, point.z) - ground);
                }
            }

            return loot;
        }

        static void AddLoot(List<LootEntry> loot, WorldRandom random, Place place, WorldPlaceSettings type,
            Func<Vector3, Vector3> onGround)
        {
            for (var item = 0; item < type.Loot.Count; item++)
            {
                var free = new List<Transform>(place.GetPoints(item));
                for (var left = random.Range(type.Loot[item].x, type.Loot[item].y); left > 0; left--)
                {
                    var choice = (int)random.Next(free.Count);
                    loot.Add(CreateEntry(item, onGround(free[choice].position)));
                    free.RemoveAt(choice);
                }
            }
        }

        /// <summary>Las ruedas y el tesoro, en las salas que dice el mapa. Las bombonas, en cualquier otro sitio menos en la entrada.</summary>
        public static List<LootEntry> CreateInteriorLoot(WorldRandom random, Interior interior, WorldPlaceSettings type)
        {
            var loot = new List<LootEntry>();
            var free = new List<Vector3>();
            for (var room = 1; room < interior.Map.Rooms.Length; room++)
            {
                var points = interior.ListLootPoints(interior.Map.Rooms[room]);
                for (var left = interior.Map.Rooms[room].Loot; left > 0; left--)
                {
                    loot.Add(TakePoint(points, LootSettings.Cog, random));
                }

                if (interior.Map.HasTreasure && room == interior.Map.TreasureRoom)
                {
                    AddItems(loot, points, LootSettings.Treasure, type, random);
                }

                free.AddRange(points);
            }

            for (var item = LootSettings.Cog + 1; item < LootSettings.Treasure; item++)
            {
                AddItems(loot, free, item, type, random);
            }

            return loot;
        }

        static void AddItems(List<LootEntry> loot, List<Vector3> points, int item, WorldPlaceSettings type, WorldRandom random)
        {
            for (var left = random.Range(type.Loot[item].x, type.Loot[item].y); left > 0; left--)
            {
                loot.Add(TakePoint(points, item, random));
            }
        }

        static LootEntry TakePoint(List<Vector3> points, int item, WorldRandom random)
        {
            var choice = (int)random.Next(points.Count);
            var entry = CreateEntry(item, points[choice] + Vector3.up * Place.GetLootHeight(item));
            points.RemoveAt(choice);
            return entry;
        }

        static LootEntry CreateEntry(int item, Vector3 position)
        {
            return new LootEntry { Stack = new ItemStack(item, 1), Position = position };
        }

        void MovePlaces()
        {
            var index = 0;
            for (var layer = 0; layer < Plan.Layers.Length; layer++)
            {
                var target = Plan.Layers[layer];
                for (var i = 0; i < target.Places.Count; i++, index++)
                {
                    var site = target.Places[i];
                    if (index == places.Count)
                    {
                        variants.Add(CreateVariants(target.Settings.Places[i].Prefabs, site, terrain.GetLayerRoot(layer)));
                        places.Add(null);
                    }

                    for (var variant = 0; variant < variants[index].Length; variant++)
                    {
                        variants[index][variant].gameObject.SetActive(variant == site.Variant);
                    }

                    places[index] = variants[index][site.Variant];
                    places[index].MoveTo(site);
                }
            }
        }

        static Place[] CreateVariants(IReadOnlyList<Place> prefabs, WorldSite site, Transform parent)
        {
            // La capa enciende y apaga a sus hijos: las variantes van dentro de uno por lugar, para que no las toque.
            var holder = new GameObject("Place").transform;
            holder.SetParent(parent, false);

            var created = new Place[prefabs.Count];
            for (var i = 0; i < created.Length; i++)
            {
                created[i] = Place.Create(prefabs[i], site, holder);
            }

            return created;
        }

        /// <summary>El plano y las alturas, con el vestido, los puntos de botín del prefab de cada lugar y los interiores.</summary>
        /// <param name="interiors">Uno por lugar. Null donde no hay.</param>
        public static int ComputeCheck(WorldPlan plan, WorldHeights heights, Dressing dressing,
            IReadOnlyList<InteriorMap> interiors)
        {
            var check = WorldRandom.Hash(heights.Check, dressing.Check);
            var index = 0;
            foreach (var layer in plan.Layers)
            {
                for (var i = 0; i < layer.Places.Count; i++)
                {
                    var prefab = layer.PrefabOf(i);
                    check = WorldRandom.Hash(check, layer.Places[i].Variant);
                    for (var item = 0; item < prefab.ItemCount; item++)
                    {
                        foreach (var point in prefab.GetPoints(item))
                        {
                            var position = prefab.transform.InverseTransformPoint(point.position);
                            check = WorldRandom.Hash(check, WorldRandom.Round(position.x), WorldRandom.Round(position.y),
                                WorldRandom.Round(position.z));
                        }
                    }

                    var interior = interiors[index++];
                    if (interior != null)
                    {
                        check = Interior.AddToCheck(check, interior, prefab);
                    }
                }
            }

            return check;
        }

        /// <summary>Lo que detecta el radar, en el orden del plano.</summary>
        public static RadarTarget[] ListTargets(WorldPlan plan)
        {
            var targets = new RadarTarget[plan.Contacts.Count];
            for (var i = 0; i < targets.Length; i++)
            {
                var contact = plan.Contacts[i];
                targets[i] = new RadarTarget(contact.Shape, (float)contact.Width,
                    new Vector3((float)contact.X, (float)contact.Height, (float)contact.Z));
            }

            return targets;
        }
    }

    /// <summary>Lo que viaja del mapa. Sin semilla, el anfitrión aún no lo ha generado.</summary>
    public struct MapId : INetworkSerializeByMemcpy, IEquatable<MapId>
    {
        public int Seed, Check;

        public bool Equals(MapId other) => Seed == other.Seed && Check == other.Check;
    }
}
