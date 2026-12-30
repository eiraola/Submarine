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
        const int TankCount = 21;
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
                var wreck = System.Array.Find(scene.GetRootGameObjects(), root => root.name == "Sea").transform.Find("Wreck").GetComponent<Place>();
                Assert.AreEqual(InitialCogs, wreck.GetPoints(LootSettings.Cog).Count);
                for (var seed = 1; seed <= 20; seed++)
                {
                    var (plan, heights) = TestMaps.Get(seed);
                    var interiors = WorldInteriors.PutInPlace(Interior.CreateMaps(plan), ListPrefabs());
                    var loot = WorldMap.CreateLoot(plan, heights, ListPrefabs(), interiors, wreck);
                    var cogs = loot.FindAll(entry => entry.Stack.Item == LootSettings.Cog).Count;
                    Assert.That(cogs, Is.InRange(119, 146), $"Ruedas de la semilla {seed}");
                    var treasures = loot.FindAll(entry => entry.Stack.Item == LootSettings.Treasure).Count;
                    Assert.AreEqual(TreasureCount, treasures, $"Tesoros de la semilla {seed}");
                    Assert.AreEqual(TankCount, loot.Count - cogs - treasures, $"Bombonas de la semilla {seed}");
                    CollectionAssert.AreEqual(loot, WorldMap.CreateLoot(plan, heights, ListPrefabs(), interiors, wreck));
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
                var places = new List<Place>();
                foreach (var type in types)
                {
                    places.Add((Place)PrefabUtility.InstantiatePrefab(type.Prefabs[0], scene));
                }

                var highest = float.MinValue;
                for (var seed = 1; seed <= 50; seed++)
                {
                    var (plan, heights) = TestMaps.Get(seed);
                    for (var i = 0; i < places.Count; i++)
                    {
                        var site = plan.Layers[0].Places[i];
                        places[i].MoveTo(site);
                        AssertIsOnTheGround(site.X, site.Z, "centro");
                        highest = types[i].HasPath ? highest : Mathf.Max(highest, (float)site.Height);
                        for (var item = 0; item < places[i].ItemCount; item++)
                        {
                            foreach (var point in places[i].GetPoints(item))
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
        public void TheInitialWreckAndItsLootRestOnTheFloat()
        {
            const float lift = 0.2f;
            const float maxHeight = 0.6f;
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var sea = System.Array.Find(scene.GetRootGameObjects(), root => root.name == "Sea").transform;
                var wreck = sea.Find("Wreck").GetComponent<Place>();
                var raft = sea.Find("WreckFloat").GetComponent<MeshCollider>();
                Physics.SyncTransforms();
                var onRaft = 0;
                for (var item = 0; item < wreck.ItemCount; item++)
                {
                    foreach (var point in wreck.GetPoints(item))
                    {
                        // Unos, dentro del barco. Los demás, en la cubierta del flotador.
                        var ray = new Ray(point.position + Vector3.up * lift, Vector3.down);
                        Assert.IsTrue(scene.GetPhysicsScene().Raycast(ray.origin, ray.direction, out var hit, lift + maxHeight), $"{point.name} en el aire");
                        Assert.GreaterOrEqual(hit.distance, lift, $"{point.name} enterrado");
                        onRaft += hit.collider == raft ? 1 : 0;
                    }
                }

                Assert.Greater(onRaft, 0, "Nada en la cubierta");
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
            var targets = WorldMap.ListTargets(plan);
            Assert.AreEqual(18, targets.Length);
            for (var i = 0; i < targets.Length; i++)
            {
                Assert.AreEqual(i < plan.Breaches.Count ? RadarShape.Ring : RadarShape.Dot, targets[i].Shape);
            }

            Assert.AreEqual(settings.InitialWreck, targets[plan.Breaches.Count].Position);

            // La chatarra, la última: pequeña y solo de la segunda capa.
            var scrap = targets[targets.Length - 1];
            Assert.AreEqual(RadarSize.Small, RadarRules.SizeOf(scrap.Width));
            Assert.Less(scrap.Position.y, settings.Layers[1].Top);
        }

        // Cada lugar tiene todas sus variantes creadas, y apagar y encender su capa no puede sacar las que no tocan.
        [Test]
        public void OnlyTheChosenVariantOfEachPlaceShowsAfterItsLayerGoesOffAndOn()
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
                    for (var layer = 0; layer < map.Plan.Layers.Length; layer++)
                    {
                        map.Terrain.SetLayerActive(layer, false);
                        map.Terrain.SetLayerActive(layer, true);
                        var shown = map.Terrain.GetLayerRoot(layer).GetComponentsInChildren<Place>();
                        Assert.AreEqual(map.Plan.Layers[layer].Places.Count, shown.Length, $"Semilla {seed}, capa {layer + 1}");
                    }
                }
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        List<Place> ListPrefabs()
        {
            var places = new List<Place>();
            foreach (var layer in settings.Layers)
            {
                foreach (var type in layer.Places)
                {
                    places.Add(type.Prefabs[0]);
                }
            }

            return places;
        }
    }
}
