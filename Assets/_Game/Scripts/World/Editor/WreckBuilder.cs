using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Crea un prefab por pecio, con su colisión y sus puntos de botín, y los apunta en WorldSettings. Los de la escena son copias
    /// suyas y cambian con ellos. Después hay que repetir «Crear flotador». Antes, «Importar naufragios».
    /// </summary>
    static class WreckBuilder
    {
        internal const string SandName = "_Arena";
        const string DebrisName = "_Restos";
        const string LifeName = "_Vida";
        const string SolidLayer = "World";

        static readonly string[] PlaceNames = { "Naufragio mediano", "Naufragio pequeño" };

        // Algo más ancho que el nadador, que mide 0,3 m de radio: por donde pasa este, pasa él sin afinar.
        const float SwimmerRadius = 0.35f;
        const float SwimmerHeight = 1.8f;
        const float SwimReach = 20f;
        const float SwimTop = 12f;

        // Del centro al botín más lejano, entre dos objetos y lo plano que tiene que ser su apoyo.
        const float LootReach = 14f;
        const float LootSpacing = 1.5f;
        const float LootRadius = 0.3f;
        const float MinUpward = 0.9f;
        const float FeetLift = 0.35f;
        const float MaxDrop = 0.25f;

        // Dentro hay pared a la vista en casi todas las direcciones.
        const int WallDirections = 8;
        const int MinWalls = 6;
        const float WallReach = 9f;

        enum Zone { Around, Inside, Top }

        // El botín del naufragio inicial, por objeto y en el orden de LootSettings. Los demás eligen entre estos mismos puntos.
        static readonly (Zone Zone, int Count)[][] Loot =
        {
            new[] { (Zone.Around, 6), (Zone.Inside, 6), (Zone.Top, 3) },
            new[] { (Zone.Around, 2), (Zone.Inside, 1) },
            new[] { (Zone.Top, 1) },
            new[] { (Zone.Inside, 1) }
        };

        // Por dentro de cada casco, para que no entren los peces: centro, giro y tamaño. El partido tiene dos.
        static readonly (Vector3 Center, float Heading, Vector3 Size)[][] Barriers =
        {
            new[]
            {
                (new Vector3(-0.4f, 2.9f, -7.1f), 18f, new Vector3(6.4f, 6f, 9.4f)),
                (new Vector3(-3.4f, 2.4f, 7.7f), -25f, new Vector3(5.5f, 5.5f, 7.8f))
            },
            new[] { (new Vector3(-3.4f, 2.4f, 0.9f), 8f, new Vector3(6.4f, 6f, 15.6f)) },
            new[] { (new Vector3(-2.3f, 2.4f, -0.3f), -7f, new Vector3(6.4f, 5.6f, 15.6f)) },
            new[] { (new Vector3(-1.7f, 3f, -0.7f), 4f, new Vector3(6.4f, 5.7f, 14.4f)) },
            new[] { (new Vector3(-0.2f, 1.5f, -0.6f), -12f, new Vector3(6.4f, 7.7f, 14.8f)) }
        };

        [MenuItem("Submarine/Escenario/Crear naufragios")]
        static void Run()
        {
            var prefabs = new Place[WreckImporter.Count];
            for (var i = 0; i < prefabs.Length; i++)
            {
                var variant = i;
                prefabs[i] = PlaceBuilder.Save($"Wreck{i + 1:00}", (place, physics) => Build(place, physics, variant));
            }

            var settings = PlaceBuilder.LoadSettings();
            SetPrefabs(settings.FindProperty("initialWreckPrefabs"), prefabs);
            foreach (var name in PlaceNames)
            {
                PlaceBuilder.FindTypes(settings, name).ForEach(type => SetPrefabs(type.FindPropertyRelative("prefabs"), prefabs));
            }

            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        static void SetPrefabs(SerializedProperty list, Place[] prefabs)
        {
            list.arraySize = prefabs.Length;
            for (var i = 0; i < prefabs.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
            }
        }

        internal static MeshFilter FindPiece(GameObject model, string ending)
        {
            return Array.Find(model.GetComponentsInChildren<MeshFilter>(), piece => piece.name.EndsWith(ending));
        }

        static void Build(Place place, PhysicsScene physics, int variant)
        {
            var model = WreckImporter.LoadModel(variant);

            // El montículo de arena es redondo y ocupa todo: su centro es el del lugar.
            var center = FindPiece(model, SandName).transform.position;
            MeshCollider debris = null;
            foreach (var piece in model.GetComponentsInChildren<MeshFilter>())
            {
                var part = PlaceBuilder.AddGroup(place.transform, piece.name.Substring(model.name.Length), piece.transform.position - center, 0f);
                part.gameObject.layer = LayerMask.NameToLayer(SolidLayer);
                var mesh = part.name == SandName ? WreckImporter.LoadSand(variant) : piece.sharedMesh;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterials = piece.GetComponent<MeshRenderer>().sharedMaterials;
                if (part.name != LifeName)
                {
                    var solid = part.gameObject.AddComponent<MeshCollider>();
                    solid.sharedMesh = mesh;
                    debris = part.name == DebrisName ? solid : debris;
                }
            }

            // Los restos se atraviesan, pero ningún objeto queda metido en ellos.
            AddLootPoints(place, physics);
            Object.DestroyImmediate(debris);
            foreach (var (middle, heading, size) in Barriers[variant])
            {
                PlaceBuilder.AddBarrier(PlaceBuilder.AddGroup(place.transform, "Interior", middle, heading), Vector3.zero, size);
            }
        }

        static void AddLootPoints(Place place, PhysicsScene physics)
        {
            var ground = PlaceBuilder.AddGroup(place.transform, "Ground", Vector3.down * 0.5f, 0f).gameObject.AddComponent<BoxCollider>();
            ground.size = new Vector3(4f * SwimReach, 1f, 4f * SwimReach);
            Physics.SyncTransforms();
            var free = ListFreePoints(physics, ground);
            Object.DestroyImmediate(ground.gameObject);

            var serialized = new SerializedObject(place);
            var groups = serialized.FindProperty("loot");
            groups.arraySize = Loot.Length;
            var root = PlaceBuilder.AddGroup(place.transform, "LootPoints", Vector3.zero, 0f);
            var chosen = new List<Vector3>();
            for (var item = 0; item < Loot.Length; item++)
            {
                var points = groups.GetArrayElementAtIndex(item).FindPropertyRelative("points");
                points.arraySize = 0;
                foreach (var (zone, count) in Loot[item])
                {
                    for (var i = 0; i < count; i++)
                    {
                        var position = TakeFarthest(free, zone, chosen);
                        var point = PlaceBuilder.AddGroup(root, $"Item{item} Point{points.arraySize + 1}",
                            position + Vector3.up * Place.GetLootHeight(item), 0f);
                        points.arraySize++;
                        points.GetArrayElementAtIndex(points.arraySize - 1).objectReferenceValue = point;
                    }
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"{place.name}: alrededor {free[Zone.Around].Count}, dentro {free[Zone.Inside].Count}, encima {free[Zone.Top].Count}");
        }

        // Los apoyos casi planos que quedan justo debajo de donde cabe un nadador que ha llegado desde fuera.
        static Dictionary<Zone, List<Vector3>> ListFreePoints(PhysicsScene physics, Collider ground)
        {
            var free = new Dictionary<Zone, List<Vector3>>
            {
                { Zone.Around, new List<Vector3>() }, { Zone.Inside, new List<Vector3>() }, { Zone.Top, new List<Vector3>() }
            };
            foreach (var feet in new SwimArea(physics, SwimReach, SwimTop, SwimmerRadius, SwimmerHeight).Feet)
            {
                if (new Vector2(feet.x, feet.z).magnitude > LootReach
                    || !physics.Raycast(feet + Vector3.up * FeetLift, Vector3.down, out var support, 2f * FeetLift)
                    || support.normal.y < MinUpward
                    || support.collider.name == DebrisName
                    || !IsFlat(physics, support.point)
                    || physics.OverlapSphere(support.point + Vector3.up * (LootRadius + 0.05f), LootRadius, new Collider[1],
                        Physics.AllLayers, QueryTriggerInteraction.Ignore) > 0)
                {
                    continue;
                }

                // Desde arriba: desde dentro, el techo podría no verse.
                physics.Raycast(new Vector3(feet.x, SwimTop, feet.z), Vector3.down, out var highest, 2f * SwimTop);
                var isCovered = highest.point.y > support.point.y + 0.1f;
                var isOnGround = support.collider == ground || support.collider.name == SandName;
                if (!isCovered)
                {
                    free[isOnGround ? Zone.Around : Zone.Top].Add(support.point);
                }
                else if (!isOnGround && IsWalled(physics, support.point + Vector3.up))
                {
                    free[Zone.Inside].Add(support.point);
                }
            }

            return free;
        }

        // Ni en la punta de un tubo ni en un borde.
        static bool IsFlat(PhysicsScene physics, Vector3 point)
        {
            foreach (var side in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                if (!physics.Raycast(point + side * LootRadius + Vector3.up * MaxDrop, Vector3.down, 2f * MaxDrop))
                {
                    return false;
                }
            }

            return true;
        }

        static bool IsWalled(PhysicsScene physics, Vector3 point)
        {
            var walls = 0;
            for (var i = 0; i < WallDirections; i++)
            {
                walls += physics.Raycast(point, Quaternion.Euler(0f, i * 360f / WallDirections, 0f) * Vector3.forward, WallReach) ? 1 : 0;
            }

            return walls >= MinWalls;
        }

        // El más apartado de los ya elegidos. Si en su zona no queda sitio, alrededor.
        static Vector3 TakeFarthest(Dictionary<Zone, List<Vector3>> free, Zone zone, List<Vector3> chosen)
        {
            var best = Vector3.zero;
            var bestDistance = -1f;
            foreach (var point in free[zone])
            {
                var distance = float.MaxValue;
                foreach (var other in chosen)
                {
                    distance = Mathf.Min(distance, Vector3.Distance(point, other));
                }

                if (distance > bestDistance)
                {
                    best = point;
                    bestDistance = distance;
                }
            }

            if (bestDistance < LootSpacing && zone != Zone.Around)
            {
                return TakeFarthest(free, Zone.Around, chosen);
            }

            chosen.Add(best);
            return best;
        }
    }
}
