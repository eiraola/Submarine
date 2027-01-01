using NUnit.Framework;
using Submarine.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Submarine.Piloting.Tests
{
    /// <summary>Reparto, empujón y cruce de los portales, y las esferas de la escena.</summary>
    public sealed class PortalTests
    {
        const string ScenePath = "Assets/_Game/Scenes/Surface.unity";
        const string SettingsPath = "Assets/_Game/Settings/VesselSettings.asset";

        // Otro reparto: cuatro sitios de seis en la primera capa.
        const int SiteCount = 6;
        const int FirstLayer = 0b001111;

        // Los cinco primeros sitios del mapa generado, de ocho, en la primera capa.
        const int GeneratedSiteCount = 8;
        const int GeneratedFirstLayer = 0b00011111;
        const int Deals = 1000;

        const float Radius = 10f;
        const float PushDistance = 3f;

        static readonly Vector3 Center = new Vector3(110f, -300f, -110f);

        // Reparto

        [TestCase(SiteCount, FirstLayer)]
        [TestCase(GeneratedSiteCount, GeneratedFirstLayer)]
        public void DealsTwoNewSitesInTheFirstLayerAndHalfTheTimesOneInTheSecond(int siteCount, int firstLayer)
        {
            var random = new System.Random(1);
            var previous = 0;
            var inSecondLayer = 0;
            for (var i = 0; i < Deals; i++)
            {
                var chosen = PortalRules.Choose(siteCount, previous, 0, firstLayer, random);
                Assert.AreEqual(2, CountSites(chosen & firstLayer), "En la primera capa");
                Assert.LessOrEqual(CountSites(chosen & ~firstLayer), 1, "En la segunda capa");
                Assert.AreEqual(0, chosen & previous, "Repetido");
                Assert.AreEqual(0, chosen >> siteCount, "Sitio que no existe");
                inSecondLayer += CountSites(chosen & ~firstLayer);
                previous = chosen;
            }

            Assert.That(inSecondLayer, Is.EqualTo(Deals / 2).Within(Deals / 20));
        }

        [TestCase(SiteCount, FirstLayer)]
        [TestCase(GeneratedSiteCount, GeneratedFirstLayer)]
        public void EverySiteComesOut(int siteCount, int firstLayer)
        {
            var random = new System.Random(1);
            var seen = 0;
            for (var i = 0; i < Deals; i++)
            {
                seen |= PortalRules.Choose(siteCount, 0, 0, firstLayer, random);
            }

            Assert.AreEqual((1 << siteCount) - 1, seen);
        }

        [TestCase(0, 0b111110, 1, TestName = "Solo queda uno, en la primera capa")]
        [TestCase(0b000011, 0b111000, 1, TestName = "Solo queda uno que no se repita")]
        [TestCase(0, 0b001111, 0, TestName = "Solo quedan en la segunda capa: ninguno")]
        [TestCase(0b000011, 0b001100, 0, TestName = "Entre repetidos y bloqueados, ninguno en la primera")]
        [TestCase(0, 0b111111, 0, TestName = "Todos bloqueados")]
        public void DealsFewerWithoutEnoughSites(int previous, int blocked, int expected)
        {
            var random = new System.Random(1);
            for (var i = 0; i < Deals; i++)
            {
                var chosen = PortalRules.Choose(SiteCount, previous, blocked, FirstLayer, random);
                Assert.AreEqual(expected, CountSites(chosen));
                Assert.AreEqual(0, chosen & (previous | blocked));
            }
        }

        // Empujón

        [TestCase(10.9f, false, true, TestName = "Al tocarla")]
        [TestCase(11.1f, false, false, TestName = "Sin llegar a tocarla")]
        [TestCase(12.9f, false, false, TestName = "Cerca, sin haberla tocado")]
        [TestCase(12.9f, true, true, TestName = "Aún no se ha alejado")]
        [TestCase(13.1f, true, false, TestName = "Ya se ha alejado")]
        public void RepelsUntilThreeMetersFromTheEdge(float distance, bool wasRepelled, bool expected)
        {
            var outwards = new Vector3(1f, -2f, 2f) / 3f;
            var isRepelled = PortalRules.TryRepel(Center, Radius, PushDistance, Center + outwards * distance, wasRepelled,
                out var direction);
            Assert.AreEqual(expected, isRepelled);
            Assert.Less(Vector3.Distance(expected ? outwards : Vector3.zero, direction), 0.001f);
        }

        [Test]
        public void RepelsUpwardsFromTheExactCenter()
        {
            Assert.IsTrue(PortalRules.TryRepel(Center, Radius, PushDistance, Center, false, out var direction));
            Assert.AreEqual(Vector3.up, direction);
        }

        // Cruce

        // A la velocidad máxima y bajando, empiece donde empiece cada paso.
        [Test]
        public void TheVesselNeverJumpsOverTheSphere()
        {
            const float deltaTime = 0.02f;
            const int offsets = 50;
            var settings = AssetDatabase.LoadAssetAtPath<VesselSettings>(SettingsPath);
            var fastest = settings.SpeedLevels[settings.SpeedLevels.Count - 1].MaxSpeed;
            var step = new Vector3(fastest, -settings.MaxVerticalSpeed, 0f) * deltaTime;
            var stepsToCenter = Mathf.CeilToInt(Radius * 2f / step.magnitude);
            for (var i = 0; i < offsets; i++)
            {
                var start = Center - step * (stepsToCenter + (float)i / offsets);
                var stepsInside = 0;
                for (var j = 0; j <= stepsToCenter * 2; j++)
                {
                    if (PortalRules.IsInside(Center, Radius, start + step * j))
                    {
                        stepsInside++;
                    }
                }

                Assert.Greater(stepsInside, 0);
            }
        }

        [TestCase(9.9f, true)]
        [TestCase(10.1f, false)]
        public void OnlyCrossesWithTheHullCenterInside(float distance, bool expected)
        {
            Assert.AreEqual(expected, PortalRules.IsInside(Center, Radius, Center + Vector3.forward * distance));
        }

        // Escena

        // Dónde está cada uno lo decide el plano del mapa.
        [Test]
        public void TheSceneHasASphereHiddenForEachSiteOfTheMap()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var sites = FindSites(scene);
                Assert.AreEqual(GeneratedSiteCount, sites.childCount);
                foreach (Transform site in sites)
                {
                    Assert.AreEqual(Radius * 2f, site.lossyScale.x, 0.001f, site.name);
                    Assert.AreEqual("Portal", LayerMask.LayerToName(site.gameObject.layer), site.name);
                    Assert.IsFalse(site.gameObject.activeSelf, $"{site.name}: se vería antes del reparto");
                    Assert.AreEqual(4, site.childCount, $"{site.name}: un modelo por fosa");
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static Transform FindSites(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Portals")
                {
                    return root.transform;
                }
            }

            Assert.Fail("Falta Portals en la escena");
            return null;
        }

        static int CountSites(int mask)
        {
            var count = 0;
            for (var i = 0; i < 8; i++)
            {
                count += (mask >> i) & 1;
            }

            return count;
        }
    }
}
