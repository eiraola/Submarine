using NUnit.Framework;
using Submarine.UI;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    public sealed class RadarScreenTextTests
    {
        const string SettingsPath = "Assets/_Game/Settings/RadarSettings.asset";
        const float PixelsPerMeter = 2f;
        const float Tolerance = 0.001f;

        RadarSettings settings;

        [OneTimeSetUp]
        public void SetUp() => settings = AssetDatabase.LoadAssetAtPath<RadarSettings>(SettingsPath);

        // Número

        [TestCase(0, "+0")]
        [TestCase(5, "+5")]
        [TestCase(-5, "-5")]
        public void HeightAlwaysHasASign(int value, string expected)
        {
            Assert.AreEqual(expected, RadarScreenText.Height(value));
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void AlmostLevelIsNeverMinusZero(float side)
        {
            var difference = side * (settings.MetersPerUnit / 2f - 0.01f);
            var value = RadarRules.HeightValue(400f, 400f + difference, settings);
            Assert.AreEqual("+0", RadarScreenText.Height(value));
        }

        [Test]
        public void TheLegendSaysTheMetersBetweenLines()
        {
            Assert.AreEqual("Líneas: cada 100 m", RadarScreenText.RangeLegend(100f));
        }

        [Test]
        public void TheOperatorLegendSaysTheMetersOfEachHeightUnit()
        {
            Assert.AreEqual("Altura: cada 1 son 60 m", RadarScreenText.HeightLegend(60f));
        }

        // Posición

        // En fracciones del alcance, sobre un mapa de 300 px de radio.
        [TestCase(0f, 1f, 0f, -300f)]
        [TestCase(0f, -1f, 0f, 300f)]
        [TestCase(1f, 0f, 300f, 0f)]
        [TestCase(-0.5f, 0.25f, -150f, -75f)]
        public void TheBowIsUpAndStarboardIsRight(float starboard, float bow, float x, float y)
        {
            var offset = new Vector2(starboard, bow) * settings.Range;
            var position = RadarScreenText.MapPosition(offset, 300f / settings.Range);
            Assert.Less(Vector2.Distance(new Vector2(x, y), position), Tolerance);
        }

        [Test]
        public void TheMapTurnsWithTheHull()
        {
            var vessel = new GameObject().AddComponent<Vessel>();
            vessel.transform.SetPositionAndRotation(new Vector3(20f, -30f, 9f), Quaternion.Euler(0f, 90f, 0f));

            // Con el rumbo a +X, lo que está a +X queda a proa.
            var offset = vessel.OffsetTo(new Vector3(70f, -80f, 9f));
            Object.DestroyImmediate(vessel.gameObject);

            var position = RadarScreenText.MapPosition(offset, PixelsPerMeter);
            Assert.Less(Vector2.Distance(new Vector2(0f, -100f), position), Tolerance);
        }

        [TestCase(0f, 50f, 0f)]
        [TestCase(50f, 0f, 90f)]
        [TestCase(-50f, 0f, -90f)]
        [TestCase(50f, 50f, 45f)]
        public void BearingIsPositiveToStarboard(float starboard, float bow, float expected)
        {
            Assert.AreEqual(expected, RadarRules.Bearing(new Vector2(starboard, bow)), Tolerance);
        }

        // Estado

        [TestCase(0.0, true, RadarStatus.Sweeping)]
        [TestCase(0.99, false, RadarStatus.Sweeping)]
        [TestCase(1.0, true, RadarStatus.Recharging)]
        [TestCase(4.99, false, RadarStatus.Recharging)]
        [TestCase(5.0, true, RadarStatus.Ready)]
        [TestCase(5.0, false, RadarStatus.NoOperator)]
        public void SweepAndRechargeComeBeforeTheOperator(double elapsed, bool hasOperator, RadarStatus expected)
        {
            Assert.AreEqual(expected, RadarScreenText.StatusOf(elapsed, hasOperator, true, settings));
        }

        [Test]
        public void IsReadyBeforeTheFirstSweep()
        {
            Assert.AreEqual(RadarStatus.Ready, RadarScreenText.StatusOf(10.0 - double.MinValue, true, true, settings));
        }

        // «Sin energía» solo sustituye a «Listo».
        [TestCase(0.99, true, RadarStatus.Sweeping)]
        [TestCase(4.99, true, RadarStatus.Recharging)]
        [TestCase(5.0, false, RadarStatus.NoOperator)]
        [TestCase(5.0, true, RadarStatus.NoEnergy)]
        public void NoEnergyOnlyReplacesReady(double elapsed, bool hasOperator, RadarStatus expected)
        {
            Assert.AreEqual(expected, RadarScreenText.StatusOf(elapsed, hasOperator, false, settings));
        }

        [Test]
        public void NoEnergyHasItsText()
        {
            Assert.AreEqual("Sin energía", RadarScreenText.Status(RadarStatus.NoEnergy));
        }
    }
}
