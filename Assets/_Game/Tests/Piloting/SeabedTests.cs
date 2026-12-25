using NUnit.Framework;
using Submarine.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Submarine.Piloting.Tests
{
    /// <summary>El relieve provisional, en una escena aparte con su propia física.</summary>
    public sealed class SeabedTests
    {
        const string PrefabPath = "Assets/_Game/Prefabs/ProvisionalSeabed.prefab";
        const string SettingsPath = "Assets/_Game/Settings/VesselSettings.asset";

        const float HalfSide = 149f;
        const float RayStep = 2f;

        // El borde es un polígono de 64 lados: entre dos vértices se mete 3 cm.
        const float RimTolerance = 0.1f;
        const float Tolerance = 0.01f;

        // Hueco que el casco deja con lo que toca (Vessel.ContactMargin).
        const float ContactMargin = 0.05f;

        // Centro y radio.
        static readonly Vector3[] Breaches = { new Vector3(-85f, -75f, 20f), new Vector3(95f, 60f, 25f) };

        Scene scene;
        PhysicsScene physics;
        VesselSettings settings;
        int obstacles;

        [OneTimeSetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewPreviewScene();
            physics = scene.GetPhysicsScene();
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            settings = AssetDatabase.LoadAssetAtPath<VesselSettings>(SettingsPath);
            obstacles = LayerMask.GetMask("World");
            Physics.SyncTransforms();
        }

        [OneTimeTearDown]
        public void TearDown() => EditorSceneManager.ClosePreviewScene(scene);

        // De 490 a 515 m, y de 600 a 515 m: ninguno llega a la otra cara de la roca.
        [TestCase(-490f, -1f, 25f, TestName = "El suelo no tiene grietas")]
        [TestCase(-600f, 1f, 85f, TestName = "El techo de la segunda capa no tiene grietas")]
        public void OnlyTheBreachesAreOpen(float height, float direction, float length)
        {
            for (var x = -HalfSide; x <= HalfSide; x += RayStep)
            {
                for (var z = -HalfSide; z <= HalfSide; z += RayStep)
                {
                    var toRim = DistanceToRim(x, z);
                    if (Mathf.Abs(toRim) < RimTolerance)
                    {
                        continue;
                    }

                    var hits = physics.Raycast(new Vector3(x, height, z), Vector3.up * direction, length, obstacles);
                    Assert.AreEqual(toRim > 0f, hits, $"En ({x}, {z})");
                }
            }
        }

        [Test]
        public void TheHullCrossesTheBreachesInAnyHeading([Values(0, 1)] int breach, [Values(0f, 45f, 90f)] float heading)
        {
            var center = Breaches[breach];
            Assert.IsFalse(CastHull(new Vector3(center.x, -480f, center.y), Vector3.down, 100f, heading, out _), "Al bajar");
            Assert.IsFalse(CastHull(new Vector3(center.x, -580f, center.y), Vector3.up, 100f, heading, out _), "Al subir");
        }

        [Test]
        public void TheHullStopsInTheDepressionsBeforeTheSecondLayer(
            [Values(0, 1, 2)] int depression, [Values(0f, 45f, 90f)] float heading)
        {
            var centers = new[] { new Vector2(80f, -90f), new Vector2(-90f, 50f), new Vector2(20f, -60f) };
            var start = new Vector3(centers[depression].x, -480f, centers[depression].y);
            Assert.IsTrue(CastHull(start, Vector3.down, 100f, heading, out var hit));

            var depth = -start.y + hit.distance;
            Assert.Greater(depth, 498f + Tolerance, "No ha entrado en la depresión");
            Assert.Less(depth, settings.SecondLayerDepth);
        }

        [Test]
        public void TheHullStopsOnTheFlatFloor()
        {
            var start = new Vector3(0f, -480f, 0f);
            Assert.IsTrue(CastHull(start, Vector3.down, 100f, 0f, out var hit));
            Assert.AreEqual(498f, -start.y + hit.distance, Tolerance);
        }

        [Test]
        public void TheRimDoesNotStopAHullSlidingOnTheFloor([Values(0, 1)] int breach, [Values(0f, 45f, 90f)] float heading)
        {
            // Desde el lado del muelle, que es llano, hasta el centro de la brecha.
            var center = Breaches[breach];
            var toBreach = Vector3.right * Mathf.Sign(center.x);
            var start = new Vector3(center.x, -498f + ContactMargin, center.y) - toBreach * 45f;
            Assert.IsFalse(CastHull(start, toBreach, 45f, heading, out _));
        }

        [TestCase(0f, 0f)]
        [TestCase(515f, 0f)]
        [TestCase(520f, 0.5f)]
        [TestCase(525f, 1f)]
        [TestCase(700f, 1f)]
        public void TheWaterChangesAroundTheLayerLimit(float depth, float expected)
        {
            Assert.AreEqual(expected, WaterView.SecondLayerShare(depth, settings.SecondLayerDepth, 5f), 0.0001f);
        }

        bool CastHull(Vector3 start, Vector3 direction, float distance, float heading, out RaycastHit hit)
        {
            return physics.BoxCast(start, settings.HullSize / 2f, direction, out hit, Quaternion.Euler(0f, heading, 0f),
                distance, obstacles, QueryTriggerInteraction.Ignore);
        }

        // Negativa dentro de una brecha.
        static float DistanceToRim(float x, float z)
        {
            var nearest = float.PositiveInfinity;
            foreach (var breach in Breaches)
            {
                var toCenter = Vector2.Distance(new Vector2(x, z), new Vector2(breach.x, breach.y));
                nearest = Mathf.Min(nearest, toCenter - breach.z);
            }

            return nearest;
        }
    }
}
