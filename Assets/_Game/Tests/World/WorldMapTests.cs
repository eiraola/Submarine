using System.Collections.Generic;
using NUnit.Framework;
using Submarine.Loot;
using Submarine.Piloting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Submarine.World.Tests
{
    /// <summary>Lo que saca del plano la partida: botín y contactos del radar.</summary>
    public sealed class WorldMapTests
    {
        const string ScenePath = "Assets/_Game/Scenes/Surface.unity";
        const int InitialCogs = 15;
        const int TankCount = 23;
        const int TreasureCount = 3;

        WorldSettings settings;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            settings = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
        }

        [Test]
        public void TheLootAddsUpToTheTotalsOfTheMap()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var wrecks = FindInitialWrecks(scene.GetRootGameObjects());
                for (var seed = 1; seed <= 20; seed++)
                {
                    var (plan, heights) = TestMaps.Get(seed);
                    var wreck = wrecks[plan.InitialWreckVariant];
                    Assert.AreEqual(InitialCogs, wreck.GetPoints(LootSettings.Cog).Count);
                    var interiors = WorldInteriors.PutInPlace(Interior.CreateMaps(plan), ListPrefabs(plan));
                    var loot = WorldMap.CreateLoot(plan, heights, ListPrefabs(plan), interiors, wreck);
                    var cogs = loot.FindAll(entry => entry.Stack.Item == LootSettings.Cog).Count;
                    Assert.That(cogs, Is.InRange(147, 176), $"Ruedas de la semilla {seed}");
                    var treasures = loot.FindAll(entry => entry.Stack.Item == LootSettings.Treasure).Count;
                    Assert.AreEqual(TreasureCount, treasures, $"Tesoros de la semilla {seed}");
                    Assert.AreEqual(TankCount, loot.Count - cogs - treasures, $"Bombonas de la semilla {seed}");
                    CollectionAssert.AreEqual(loot, WorldMap.CreateLoot(plan, heights, ListPrefabs(plan), interiors, wreck));
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // También en lo alto de una montaña: el botín cae en suelo de menos de 15 grados, a la altura del lugar.
        [Test]
        public void ThePlacesOfTheMountainsStandOnTheGroundWithTheirLootAtHand()
        {
            const float maxAngle = 15f;
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var types = settings.Layers[0].Places;
                var created = new Dictionary<Place, Place>();

                var highest = float.MinValue;
                for (var seed = 1; seed <= 50; seed++)
                {
                    var (plan, heights) = TestMaps.Get(seed);
                    for (var i = 0; i < types.Count; i++)
                    {
                        var site = plan.Layers[0].Places[i];
                        var prefab = plan.Layers[0].PrefabOf(i);
                        if (!created.TryGetValue(prefab, out var place))
                        {
                            created.Add(prefab, place = (Place)PrefabUtility.InstantiatePrefab(prefab, scene));
                        }

                        place.MoveTo(site);
                        AssertIsOnTheGround(site.X, site.Z, "centro");
                        highest = types[i].HasPath ? highest : Mathf.Max(highest, (float)site.Height);
                        for (var item = 0; item < place.ItemCount; item++)
                        {
                            foreach (var point in place.GetPoints(item))
                            {
                                AssertIsOnTheGround(point.position.x, point.position.z, point.name);
                            }
                        }

                        void AssertIsOnTheGround(float x, float z, string part)
                        {
                            var where = $"Semilla {seed}, {types[i].Name}, {part}";
                            Assert.AreEqual((float)site.Height, heights.Height(0, x, z), settings.Unevenness.Height / 2f + 0.01f, where);
                            Assert.Less(heights.Slope(0, x, z), Mathf.Tan(maxAngle * Mathf.Deg2Rad), where);
                        }
                    }
                }

                Assert.Greater(highest, -300f, "Ningún naufragio sube a la montaña");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void TheInitialWreckAndItsLootRestOnTheFloat([NUnit.Framework.Range(0, 4)] int variant)
        {
            const float lift = 0.2f;
            const float maxHeight = 0.6f;
            const float margin = 0.01f;
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var roots = scene.GetRootGameObjects();
                var wrecks = FindInitialWrecks(roots);
                for (var i = 0; i < wrecks.Length; i++)
                {
                    Assert.AreSame(settings.InitialWreckPrefabs[i], PrefabUtility.GetCorrespondingObjectFromSource(wrecks[i]), "Otro orden");
                    Assert.IsNotNull(wrecks[i].transform.Find("BeaconLight"), "Sin baliza");
                    wrecks[i].gameObject.SetActive(i == variant);
                }

                var wreck = wrecks[variant];
                var raft = System.Array.Find(roots, root => root.name == "WreckFloat").GetComponent<MeshCollider>();
                Physics.SyncTransforms();
                var physics = scene.GetPhysicsScene();
                for (var item = 0; item < wreck.ItemCount; item++)
                {
                    foreach (var point in wreck.GetPoints(item))
                    {
                        // Unos, dentro del barco o encima. Los demás, en su arena o en la cubierta del flotador.
                        var ray = new Ray(point.position + Vector3.up * lift, Vector3.down);
                        Assert.IsTrue(physics.Raycast(ray.origin, ray.direction, out var hit, lift + maxHeight, Physics.AllLayers,
                            QueryTriggerInteraction.Ignore), $"{point.name} en el aire");
                        Assert.GreaterOrEqual(hit.distance, lift, $"{point.name} enterrado");
                    }
                }

                // Llana bajo todo el montículo de arena, que es lo más ancho.
                var sand = wreck.transform.Find("_Arena").GetComponent<MeshRenderer>().bounds;
                for (var x = sand.min.x; x <= sand.max.x; x++)
                {
                    for (var z = sand.min.z; z <= sand.max.z; z++)
                    {
                        Assert.IsTrue(raft.Raycast(new Ray(new Vector3(x, wreck.transform.position.y + 1f, z), Vector3.down), out var deck, 2f));
                        Assert.AreEqual(wreck.transform.position.y, deck.point.y, margin, $"Cubierta en {x}, {z}");
                    }
                }

                Assert.Greater(raft.bounds.min.y, settings.FloatGroundTop + settings.Unevenness.Height, "Toca la montaña");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // El identificador de un contacto es su puesto: tiene que ser el mismo en todos los equipos y caber en un byte.
        [Test]
        public void TheRadarTargetsKeepTheirOrder()
        {
            var plan = WorldPlanner.Create(1, settings);
            var first = WorldMap.ListTargets(plan, 0);
            var second = WorldMap.ListTargets(plan, 1);
            var counts = new[] { 12, 11, 6, 4 };
            for (var layer = 0; layer < counts.Length; layer++)
            {
                // Las bocas: primero las del techo y después las del suelo.
                var targets = WorldMap.ListTargets(plan, layer);
                Assert.AreEqual(counts[layer], targets.Count);
                var ceilingCount = plan.Layers[layer].CeilingBreaches.Count;
                var breachCount = ceilingCount + plan.Layers[layer].FloorBreaches.Count;
                for (var i = 0; i < targets.Count; i++)
                {
                    Assert.AreEqual(i < breachCount ? RadarShape.Ring : RadarShape.Dot, targets[i].Shape);
                    if (i < breachCount)
                    {
                        Assert.AreEqual(i < ceilingCount ? settings.Layers[layer].Top : settings.Layers[layer].Floor, targets[i].Position.y);
                    }
                }
            }

            Assert.AreEqual(settings.InitialWreck, first[plan.Layers[0].FloorBreaches.Count].Position);

            // La chatarra, la última y pequeña.
            Assert.AreEqual(RadarSize.Small, RadarRules.SizeOf(second[second.Count - 1].Width));
        }

        // Cada lugar tiene todas sus variantes creadas, y cambiar de fosa no puede sacar las que no tocan ni las de la otra.
        [Test]
        public void OnlyTheChosenVariantsAndTheSurfaceOfTheLoadedTrenchShow()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                WorldMap map = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    map = map != null ? map : root.GetComponentInChildren<WorldMap>(true);
                }

                foreach (var seed in new[] { 1, 4 })
                {
                    // Desde el segundo mapa, los interiores vacían el anterior con Destroy, que en el editor protesta.
                    LogAssert.ignoreFailingMessages = seed != 1;
                    map.Generate(seed);
                    var check = map.Check;
                    var wrecks = FindInitialWrecks(scene.GetRootGameObjects());
                    for (var i = 0; i < wrecks.Length; i++)
                    {
                        Assert.AreEqual(i == map.Plan.InitialWreckVariant, wrecks[i].gameObject.activeSelf, $"Semilla {seed}, naufragio inicial {i + 1}");
                    }

                    foreach (var layer in new[] { 1, 0, 3, 2, 0 })
                    {
                        map.Load(layer);
                        var shown = map.GetComponentsInChildren<Place>();
                        Assert.AreEqual(map.Plan.Layers[layer].Places.Count, shown.Length, $"Semilla {seed}, fosa {layer + 1}");
                        Assert.AreEqual(check, map.Check);
                        var beams = System.Array.FindAll(map.gameObject.scene.GetRootGameObjects(), root => root.transform.Find("BreachBeam1") != null);
                        Assert.AreEqual(1, beams.Length);
                        var lit = 0;
                        foreach (Transform beam in beams[0].transform)
                        {
                            lit += beam.name.StartsWith("BreachBeam") && beam.gameObject.activeSelf ? 1 : 0;
                        }

                        Assert.AreEqual(map.Plan.Layers[layer].CeilingBreaches.Count + map.Plan.Layers[layer].FloorBreaches.Count, lit, $"Haces, fosa {layer + 1}");
                        Assert.AreEqual(settings.GetSurface(layer), SeaLevel.Height);
                        foreach (var name in new[] { "World", "Water", "Wreck", "WreckFloat", "Limits", "Ladder", "Factory", "Store", "Sign" })
                        {
                            var root = System.Array.Find(scene.GetRootGameObjects(), root => root.name == name);
                            Assert.AreEqual(layer == 0, root.activeSelf, $"{name}, fosa {layer + 1}");
                        }
                    }
                }
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
                SeaLevel.Height = 0f;
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static Place[] FindInitialWrecks(GameObject[] roots)
        {
            return System.Array.Find(roots, root => root.name == "Wreck").GetComponentsInChildren<Place>(true);
        }

        static List<Place> ListPrefabs(WorldPlan plan)
        {
            var places = new List<Place>();
            foreach (var layer in plan.Layers)
            {
                for (var i = 0; i < layer.Places.Count; i++)
                {
                    places.Add(layer.PrefabOf(i));
                }
            }

            return places;
        }
    }
}
