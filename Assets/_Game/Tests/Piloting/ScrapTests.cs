using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Submarine.Piloting.Tests
{
    /// <summary>La chatarra de la segunda capa, en una escena aparte con su propia física.</summary>
    public sealed class ScrapTests
    {
        const string PrefabPath = "Assets/_Game/Prefabs/Scrap.prefab";
        const string SettingsPath = "Assets/_Game/Settings/VesselSettings.asset";
        const int CogCount = 10;

        // Media rueda, más o menos.
        const float CogRadius = 0.3f;

        Scene scene;
        GameObject scrap;

        [OneTimeSetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewPreviewScene();
            scrap = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            Physics.SyncTransforms();
        }

        [OneTimeTearDown]
        public void TearDown() => EditorSceneManager.ClosePreviewScene(scene);

        [Test]
        public void HasTenCogsOutsideTheWreckage()
        {
            var points = scrap.transform.Find("CogPoints");
            Assert.AreEqual(CogCount, points.childCount);

            var overlaps = new Collider[1];
            foreach (Transform point in points)
            {
                var count = scene.GetPhysicsScene().OverlapSphere(point.position, CogRadius, overlaps,
                    LayerMask.GetMask("World"), QueryTriggerInteraction.Ignore);
                Assert.AreEqual(0, count, point.name);
            }
        }

        [Test]
        public void IsASmallDotOnlyInTheSecondLayer()
        {
            var target = scrap.GetComponent<RadarTarget>();
            var limit = AssetDatabase.LoadAssetAtPath<VesselSettings>(SettingsPath).SecondLayerDepth;
            const float depth = 700f;

            Assert.AreEqual(RadarSize.Small, RadarRules.SizeOf(target.Width));
            Assert.IsTrue(RadarRules.IsSameLayer(target.Shape, limit + 1f, depth, limit));
            Assert.IsFalse(RadarRules.IsSameLayer(target.Shape, limit - 1f, depth, limit));
        }
    }
}
