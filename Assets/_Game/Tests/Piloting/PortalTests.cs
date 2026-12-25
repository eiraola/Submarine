using NUnit.Framework;
using Submarine.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Submarine.Piloting.Tests
{
    /// <summary>Reparto, empujón y cruce de los portales, y los seis sitios de la escena.</summary>
    public sealed class PortalTests
    {
        const string ScenePath = "Assets/_Game/Scenes/Surface.unity";
        const string MaterialPath = "Assets/_Game/Materials/Portal.mat";
        const string SettingsPath = "Assets/_Game/Settings/VesselSettings.asset";

        // Los cuatro primeros sitios, de seis, en la primera capa.
        const int SiteCount = 6;
        const int FirstLayer = 0b001111;
        const int AllSites = 0b111111;
        const int Deals = 1000;

        const float Radius = 10f;
        const float PushDistance = 3f;
        const float HalfSide = 150f;

        static readonly Vector3 Center = new Vector3(110f, -300f, -110f);

        // En planta: X y Z.
        static readonly Vector2[] Breaches = { new Vector2(-85f, -75f), new Vector2(95f, 60f) };
        static readonly Vector2 Scrap = new Vector2(-60f, 100f);
        static readonly Rect Ledge = Rect.MinMaxRect(-30f, 90f, 30f, 150f);
        const float LedgeHeight = -250f;

        // Reparto

        [Test]
        public void DealsTwoNewSitesWithOneInTheFirstLayer()
        {
            var random = new System.Random(1);
            var previous = 0;
            for (var i = 0; i < Deals; i++)
            {
                var chosen = PortalRules.Choose(SiteCount, previous, 0, FirstLayer, random);
                Assert.AreEqual(2, CountSites(chosen));
                Assert.AreNotEqual(0, chosen & FirstLayer, "Ninguno en la primera capa");
                Assert.AreEqual(0, chosen & previous, "Repetido");
                Assert.AreEqual(0, chosen & ~AllSites, "Sitio que no existe");
                previous = chosen;
            }
        }

        [Test]
        public void EverySiteComesOut()
        {
            var random = new System.Random(1);
            var seen = 0;
            for (var i = 0; i < Deals; i++)
            {
                seen |= PortalRules.Choose(SiteCount, 0, 0, FirstLayer, random);
            }

            Assert.AreEqual(AllSites, seen);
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

        [Test]
        public void TheSitesKeepTheirDistances()
        {
            var secondLayer = AssetDatabase.LoadAssetAtPath<VesselSettings>(SettingsPath).SecondLayerDepth;
            var range = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath).GetFloat("_Range");
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var sites = FindSites(scene);
                Assert.AreEqual(SiteCount, sites.childCount);
                foreach (Transform site in sites)
                {
                    CheckSite(site, secondLayer, range);
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static void CheckSite(Transform site, float secondLayer, float range)
        {
            var center = site.position;
            var plan = new Vector2(center.x, center.z);
            Assert.AreEqual(Radius * 2f, site.lossyScale.x, 0.001f, site.name);
            Assert.AreEqual("Portal", LayerMask.LayerToName(site.gameObject.layer), site.name);
            Assert.IsFalse(site.gameObject.activeSelf, $"{site.name}: se vería antes del reparto");

            Assert.GreaterOrEqual(HalfSide - Mathf.Max(Mathf.Abs(plan.x), Mathf.Abs(plan.y)), 35f, $"{site.name}: pared");
            foreach (var breach in Breaches)
            {
                Assert.GreaterOrEqual(Vector2.Distance(plan, breach), 55f, $"{site.name}: brecha");
            }

            var ledge = new Vector2(Mathf.Clamp(plan.x, Ledge.xMin, Ledge.xMax), Mathf.Clamp(plan.y, Ledge.yMin, Ledge.yMax));
            Assert.GreaterOrEqual(Vector2.Distance(plan, ledge), 80f, $"{site.name}: repisa");
            Assert.Greater(Vector3.Distance(center, new Vector3(ledge.x, LedgeHeight, ledge.y)), range,
                $"{site.name}: se ve desde el naufragio");

            if (-center.y > secondLayer)
            {
                Assert.Greater(Vector2.Distance(plan, Scrap), 90f, $"{site.name}: chatarra");
            }

            // Con sitio alrededor para el casco, con cualquier rumbo.
            var walls = new Collider[1];
            var count = site.gameObject.scene.GetPhysicsScene().OverlapSphere(center, 25f, walls, LayerMask.GetMask("World"),
                QueryTriggerInteraction.Ignore);
            Assert.AreEqual(0, count, $"{site.name}: toca el mapa");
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
