using System;
using System.Collections;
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
    /// El mapa de la partida y la fosa cargada, la misma para todos. Por la red solo viajan la semilla y la fosa: cada equipo
    /// decide el mapa entero al empezar, comprueba que le ha salido el mismo que al anfitrión y monta solo esa fosa.
    /// </summary>
    public sealed class WorldMap : NetworkBehaviour
    {
        const int LootTask = 201;

        // Metros. Lo que ocupa un alga o una concha, a esa altura para no contar el suelo.
        const float ForageRadius = 0.5f;
        const float ForageHeight = 0.7f;

        const string SolidLayer = "World";

        static readonly ProfilerMarker GenerateMarker = new ProfilerMarker("World.Map");
        static readonly ProfilerMarker LoadMarker = new ProfilerMarker("World.Load");

        [SerializeField] WorldSettings settings;
        [SerializeField] WorldTerrain terrain;
        [SerializeField] Dressing dressing;
        [SerializeField] WorldInteriors interiors;
        [SerializeField] Radar radar;

        [Tooltip("Los de la escena, en el orden de WorldSettings: en el mismo sitio en todos los mapas, con todo su botín. Solo se ve el que toca.")]
        [SerializeField] Place[] initialWrecks;

        [Tooltip("El haz de cada brecha. Tantos como la fosa con más brechas, sumadas las del suelo y las del techo. El mapa los coloca, con su centro a esta altura sobre el suelo o bajo el techo.")]
        [SerializeField] Transform[] breachBeams;
        [SerializeField] float beamHeight = 10f;

        [Tooltip("Lo que es fijo y de la primera fosa: muelle, isla, límites, agua, naufragio y flotador. En las demás se apaga.")]
        [SerializeField] GameObject[] surface;

        readonly NetworkVariable<MapId> shared = new NetworkVariable<MapId>();

        // Por capas, en el orden de su tabla. Entre mapas solo cambian de sitio, y de las variantes de cada uno se ve la que toca.
        readonly List<Place> places = new List<Place>();
        readonly List<Place[]> variants = new List<Place[]>();

        // De la que cuelgan los de cada fosa. Solo está encendida la de la cargada.
        readonly List<GameObject> placeRoots = new List<GameObject>();

        /// <summary>Hay otro mapa u otra fosa, ya entera.</summary>
        public event Action Changed;

        public WorldTerrain Terrain => terrain;
        public WorldInteriors Interiors => interiors;

        /// <summary>Null hasta el primer mapa.</summary>
        public WorldPlan Plan { get; private set; }

        /// <summary>La fosa cargada, desde 0.</summary>
        public int Layer { get; private set; }

        /// <summary>Las algas y las conchas de la fosa cargada, sin identificadores. Las reparte el anfitrión en cada inmersión: null en los clientes.</summary>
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
                    LoadShared(shared.Value);
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            shared.OnValueChanged -= OnSharedChanged;
            StopAllCoroutines();

            // Es estático: el menú y la próxima partida empiezan con la superficie en su sitio.
            SeaLevel.Height = 0f;
        }

        void OnSharedChanged(MapId previous, MapId current) => StartCoroutine(LoadNextFrame());

        // Cargar deja el equipo parado: antes sale lo que tenga que enviar en este fotograma, como la señal de que sigue ahí.
        IEnumerator LoadNextFrame()
        {
            yield return null;
            LoadShared(shared.Value);
        }

        void LoadShared(MapId map)
        {
            if (Plan == null || Plan.Seed != map.Seed)
            {
                Generate(map.Seed, map.Layer);
            }
            else if (Layer != map.Layer)
            {
                Load(map.Layer);
            }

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

        /// <summary>Decide un mapa entero y monta una de sus fosas. En este equipo, y de una vez: al volver, todo está en su sitio.</summary>
        public void Generate(int seed, int layer = 0)
        {
            using var _ = GenerateMarker.Auto();
            var start = Time.realtimeSinceStartupAsDouble;
            Plan = WorldPlanner.Create(seed, settings);
            terrain.Generate(Plan);
            dressing.Generate(Plan, terrain.Heights);
            MovePlaces();
            interiors.Generate(Plan, places);
            Check = ComputeCheck(Plan, terrain.Heights, dressing, interiors.Maps);
            Load(layer);
            Debug.Log($"[Mapa] semilla={seed} comprobacion={Check} ms={(Time.realtimeSinceStartupAsDouble - start) * 1000.0:F0}");
        }

        /// <summary>Monta otra fosa del mapa en vez de la que había. En este equipo, y de una vez.</summary>
        public void Load(int layer)
        {
            using var _ = LoadMarker.Auto();
            var start = Time.realtimeSinceStartupAsDouble;
            Layer = layer;
            SeaLevel.Height = settings.GetSurface(layer);
            terrain.Load(layer);
            dressing.Load(layer);
            for (var i = 0; i < placeRoots.Count; i++)
            {
                placeRoots[i].SetActive(i == layer);
            }

            foreach (var part in surface)
            {
                part.SetActive(layer == 0);
            }

            MoveBeams();
            Physics.SyncTransforms();
            radar.SetTargets(ListTargets(Plan, layer));

            // Con todo lo sólido en su sitio. Los clientes no las reparten.
            if (!IsSpawned || IsServer)
            {
                ForagePoints = ForagePlanner.Create(Plan, settings, terrain.Heights, layer, CreateLoot(), IsFree);
            }

            Changed?.Invoke();

            // Ahora, que no se ve, y no de golpe un rato después.
            GC.Collect();
            Debug.Log($"[Fosa] {layer + 1} ms={(Time.realtimeSinceStartupAsDouble - start) * 1000.0:F0}");
        }

        /// <summary>El centro del casco ha entrado en el pozo de una brecha: a qué fosa pasa y dónde aparece en ella, en el eje.</summary>
        public bool TryFindCrossing(Vector3 hull, out int layer, out Vector3 exit) => TryFindCrossing(Plan, settings, Layer, hull, out layer, out exit);

        /// <param name="from">La fosa cargada, desde 0.</param>
        public static bool TryFindCrossing(WorldPlan plan, WorldSettings settings, int from, Vector3 hull, out int layer, out Vector3 exit)
        {
            layer = from;
            exit = default;
            List<WorldSite> breaches;
            if (from < settings.Layers.Count - 1 && hull.y <= settings.Layers[from].Floor - settings.CrossingDepth)
            {
                layer = from + 1;
                exit.y = settings.Layers[layer].Top - settings.CrossingExit;
                breaches = plan.Layers[from].FloorBreaches;
            }
            else if (from > 0 && hull.y >= settings.Layers[from].Top + settings.CrossingDepth)
            {
                layer = from - 1;
                exit.y = settings.Layers[layer].Floor + settings.CrossingExit;
                breaches = plan.Layers[from].CeilingBreaches;
            }
            else
            {
                return false;
            }

            // Una depresión baja casi lo mismo que hay que entrar en un pozo: no basta con la altura.
            foreach (var breach in breaches)
            {
                if (breach.DistanceTo(hull.x, hull.z) < breach.Width / 2.0)
                {
                    exit.x = breach.X;
                    exit.z = breach.Z;
                    return true;
                }
            }

            return false;
        }

        // Asoman de su pozo, por el techo o por el suelo. Los que sobran en esta fosa se apagan.
        void MoveBeams()
        {
            var layer = Plan.Layers[Layer];
            var ceilingCount = layer.CeilingBreaches.Count;
            for (var i = 0; i < breachBeams.Length; i++)
            {
                var isUsed = i < ceilingCount + layer.FloorBreaches.Count;
                breachBeams[i].gameObject.SetActive(isUsed);
                if (isUsed)
                {
                    var breach = i < ceilingCount ? layer.CeilingBreaches[i] : layer.FloorBreaches[i - ceilingCount];
                    var height = i < ceilingCount ? layer.Settings.Top - beamHeight : layer.Settings.Floor + beamHeight;
                    breachBeams[i].position = new Vector3(breach.X, height, breach.Z);
                }
            }
        }

        static bool IsFree(Vector3 ground)
        {
            return !Physics.CheckSphere(ground + Vector3.up * ForageHeight, ForageRadius, LayerMask.GetMask(SolidLayer),
                QueryTriggerInteraction.Ignore);
        }

        /// <summary>Solo en el anfitrión. Los demás generan el que tiene ahora.</summary>
        public void Publish() => shared.Value = new MapId { Seed = Plan.Seed, Check = Check, Layer = (byte)Layer };

        /// <summary>Solo en el anfitrión. Todo el botín del mapa, el de todas las fosas, sin identificadores.</summary>
        public List<LootEntry> CreateLoot() =>
            CreateLoot(Plan, terrain.Heights, places, interiors.ByPlace, initialWrecks[Plan.InitialWreckVariant]);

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
                var first = loot.Count;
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

                for (var i = first; i < loot.Count; i++)
                {
                    var entry = loot[i];
                    entry.Layer = (byte)layer;
                    loot[i] = entry;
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
            for (var i = 0; i < initialWrecks.Length; i++)
            {
                initialWrecks[i].gameObject.SetActive(i == Plan.InitialWreckVariant);
            }

            var index = 0;
            for (var layer = 0; layer < Plan.Layers.Length; layer++)
            {
                var target = Plan.Layers[layer];
                if (layer == placeRoots.Count)
                {
                    // Apagada antes de llenarla: sus lugares no se activan hasta que haga falta.
                    var root = new GameObject($"Places {layer + 1}");
                    root.SetActive(false);
                    root.transform.SetParent(transform, false);
                    placeRoots.Add(root);
                }

                for (var i = 0; i < target.Places.Count; i++, index++)
                {
                    var site = target.Places[i];
                    if (index == places.Count)
                    {
                        variants.Add(CreateVariants(target.Settings.Places[i].Prefabs, site, placeRoots[layer].transform));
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
            var created = new Place[prefabs.Count];
            for (var i = 0; i < created.Length; i++)
            {
                created[i] = Place.Create(prefabs[i], site, parent);
            }

            return created;
        }

        /// <summary>El plano y las alturas, con el vestido, los puntos de botín del prefab de cada lugar y los interiores.</summary>
        /// <param name="interiors">Uno por lugar. Null donde no hay.</param>
        public static int ComputeCheck(WorldPlan plan, WorldHeights heights, Dressing dressing,
            IReadOnlyList<InteriorMap> interiors)
        {
            var check = WorldRandom.Hash(heights.Check, dressing.Check, plan.InitialWreckVariant);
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

        /// <summary>Lo que detecta el radar en una fosa, en el orden del plano.</summary>
        public static List<RadarTarget> ListTargets(WorldPlan plan, int layer)
        {
            var targets = new List<RadarTarget>();
            foreach (var contact in plan.Contacts)
            {
                if (contact.Layer == layer)
                {
                    targets.Add(new RadarTarget(contact.Shape, (float)contact.Width,
                        new Vector3((float)contact.X, (float)contact.Height, (float)contact.Z)));
                }
            }

            return targets;
        }
    }

    /// <summary>Lo que viaja del mapa. Sin semilla, el anfitrión aún no lo ha generado.</summary>
    public struct MapId : INetworkSerializeByMemcpy, IEquatable<MapId>
    {
        public int Seed, Check;

        /// <summary>La fosa cargada.</summary>
        public byte Layer;

        public bool Equals(MapId other) => Seed == other.Seed && Check == other.Check && Layer == other.Layer;
    }
}
