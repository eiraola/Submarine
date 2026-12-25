using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    public sealed class RadarRulesTests
    {
        const string SettingsPath = "Assets/_Game/Settings/RadarSettings.asset";
        const float Depth = 400f;
        const float LayerLimit = 520f;
        const float FullPower = 1f;
        const float HalfPower = 0.5f;

        RadarSettings settings;

        [OneTimeSetUp]
        public void SetUp() => settings = AssetDatabase.LoadAssetAtPath<RadarSettings>(SettingsPath);

        // Altura

        // Los límites salen de los ajustes: unidades del indicador y metros de más o de menos.
        [TestCase(0f, 0f, 0)]
        [TestCase(0.5f, -0.01f, 0)]
        [TestCase(0.5f, 0f, 1)]
        [TestCase(1.5f, -0.01f, 1)]
        [TestCase(1.5f, 0f, 2)]
        [TestCase(2.5f, -0.01f, 2)]
        [TestCase(2.5f, 0f, 3)]
        [TestCase(3.5f, -0.01f, 3)]
        [TestCase(3.5f, 0f, 4)]
        [TestCase(3.8f, 0f, 4)]
        [TestCase(4.5f, -0.01f, 4)]
        [TestCase(4.5f, 0f, 5)]
        [TestCase(5f, 0f, 5)]
        public void HeightRoundsHalvesAwayFromZeroOnBothSides(float units, float extra, int expected)
        {
            var difference = units * settings.MetersPerUnit + extra;
            Assert.AreEqual(expected, RadarRules.HeightValue(Depth, Depth - difference, settings), "Por encima");
            Assert.AreEqual(-expected, RadarRules.HeightValue(Depth, Depth + difference, settings), "Por debajo");
        }

        // Alcance

        [TestCase(1f, 0f, true)]
        [TestCase(-1f, 0f, true)]
        [TestCase(1f, 0.01f, false)]
        [TestCase(-1f, -0.01f, false)]
        public void TheVerticalLimitIsNotRounded(float side, float extra, bool expected)
        {
            var contactDepth = Depth + side * settings.VerticalRange + extra;
            Assert.AreEqual(expected, RadarRules.IsInVerticalRange(Depth, contactDepth, settings));
            Assert.AreEqual(expected, RadarRules.IsDetected(new Vector2(0f, 100f), Depth, contactDepth, 0f, FullPower, settings));
            Assert.AreEqual(expected, RadarRules.IsDetected(Vector2.zero, Depth, contactDepth, 0f, FullPower, settings), "Encima");
        }

        [TestCase(0f, true)]
        [TestCase(0.01f, false)]
        public void DetectsUpToTheHorizontalRange(float beyond, bool expected)
        {
            var offset = new Vector2(0f, settings.Range + beyond);
            Assert.AreEqual(expected, RadarRules.IsDetected(offset, Depth, Depth, 0f, FullPower, settings));
        }

        [TestCase(0f, true)]
        [TestCase(30f, true)]
        [TestCase(30.01f, false)]
        [TestCase(330f, true)]
        [TestCase(329.99f, false)]
        [TestCase(180f, false)]
        public void DetectsUpToHalfTheBeamOnEachSide(float direction, bool expected)
        {
            Assert.AreEqual(expected, RadarRules.IsDetected(new Vector2(0f, 100f), Depth, Depth, direction, FullPower, settings));
        }

        [TestCase(100f, 0f, 90f)]
        [TestCase(-100f, 0f, 270f)]
        [TestCase(0f, -100f, 180f)]
        public void DirectionsGrowToStarboard(float starboard, float bow, float direction)
        {
            var offset = new Vector2(starboard, bow);
            Assert.IsTrue(RadarRules.IsDetected(offset, Depth, Depth, direction, FullPower, settings));
            Assert.IsFalse(RadarRules.IsDetected(offset, Depth, Depth, direction + 180f, FullPower, settings));
        }

        [TestCase(9.99f, true)]
        [TestCase(10f, false)]
        public void WhatIsVeryNearIsDetectedInAnyDirection(float distance, bool expected)
        {
            Assert.AreEqual(expected, RadarRules.IsDetected(new Vector2(0f, distance), Depth, Depth, 180f, FullPower, settings));
        }

        // Con menos energía

        [TestCase(124f, true)]
        [TestCase(126f, false)]
        public void HalfPowerHalvesTheHorizontalRange(float distance, bool expected)
        {
            var offset = new Vector2(0f, distance);
            Assert.AreEqual(expected, RadarRules.IsDetected(offset, Depth, Depth, 0f, HalfPower, settings));
            Assert.IsTrue(RadarRules.IsInRange(offset, Depth, Depth, settings), "Un contacto ya visto se sigue dibujando");
        }

        [TestCase(14f, true)]
        [TestCase(-14f, true)]
        [TestCase(16f, false)]
        [TestCase(-16f, false)]
        public void HalfPowerHalvesTheBeam(float direction, bool expected)
        {
            var offset = new Vector2(0f, 100f);
            Assert.AreEqual(expected, RadarRules.IsDetected(offset, Depth, Depth, direction, HalfPower, settings));
        }

        [TestCase(9.99f, true)]
        [TestCase(10f, false)]
        public void HalfPowerKeepsTheCenterRadius(float distance, bool expected)
        {
            var offset = new Vector2(0f, distance);
            Assert.AreEqual(expected, RadarRules.IsDetected(offset, Depth, Depth, 180f, HalfPower, settings));
        }

        [TestCase(1f, 0f, true)]
        [TestCase(-1f, 0f, true)]
        [TestCase(1f, 0.01f, false)]
        [TestCase(-1f, -0.01f, false)]
        public void HalfPowerKeepsTheVerticalRange(float side, float extra, bool expected)
        {
            var contactDepth = Depth + side * settings.VerticalRange + extra;
            var offset = new Vector2(0f, 100f);
            Assert.AreEqual(expected, RadarRules.IsDetected(offset, Depth, contactDepth, 0f, HalfPower, settings));
        }

        [Test]
        public void ASweepWithOtherPowerIsNotEqual()
        {
            var sweep = new RadarSweep { StartTime = 5.0, Direction = 90f, Power = FullPower };
            var other = sweep;
            Assert.IsTrue(sweep.Equals(other));

            other.Power = HalfPower;
            Assert.IsFalse(sweep.Equals(other));
        }

        // Al dibujar: se oculta fuera de alcance y vuelve al entrar, mire a donde mire el radar.
        // Posición y altura, en fracciones de los alcances; «beyond», metros más allá.
        [TestCase(0f, -1f, 0f, 0f, true)]
        [TestCase(-1f, 0f, 1f, 0f, true)]
        [TestCase(0f, -1f, 0f, 0.01f, false)]
        [TestCase(0.73f, 0.73f, 0f, 0f, false)]
        [TestCase(0f, -0.66f, 1f, 0.01f, false)]
        [TestCase(0f, -0.66f, -1f, 0.01f, false)]
        public void AContactIsShownInRangeWithoutLookingAtTheAngle(float starboard, float bow, float height, float beyond, bool expected)
        {
            var offset = new Vector2(starboard, bow) * settings.Range;
            var difference = height * settings.VerticalRange;

            // Los metros de más van en el límite que se prueba: el vertical si hay altura.
            if (height == 0f)
            {
                offset += offset.normalized * beyond;
            }
            else
            {
                difference += Mathf.Sign(height) * beyond;
            }

            Assert.AreEqual(expected, RadarRules.IsInRange(offset, Depth, Depth + difference, settings));
        }

        // Dirección recibida

        [TestCase(0f, 0f)]
        [TestCase(359f, 359f)]
        [TestCase(360f, 0f)]
        [TestCase(-90f, 270f)]
        [TestCase(765f, 45f)]
        public void NormalizesTheDirection(float direction, float expected)
        {
            Assert.IsTrue(RadarRules.TryNormalizeDirection(direction, out var normalized));
            Assert.AreEqual(expected, normalized, 0.001f);
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void RejectsADirectionThatIsNotFinite(float direction)
        {
            Assert.IsFalse(RadarRules.TryNormalizeDirection(direction, out _));
        }

        // Capas

        [TestCase(519f, 512f, true)]
        [TestCase(520f, 512f, false)]
        [TestCase(519f, 520f, false)]
        [TestCase(520f, 520f, true)]
        public void OnlyRingsBelongToBothLayers(float vesselDepth, float contactDepth, bool expected)
        {
            Assert.AreEqual(expected, RadarRules.IsSameLayer(RadarShape.Dot, vesselDepth, contactDepth, LayerLimit));
            Assert.IsTrue(RadarRules.IsSameLayer(RadarShape.Ring, vesselDepth, contactDepth, LayerLimit));
        }

        // Contactos

        [TestCase(9.99f, RadarSize.Small)]
        [TestCase(10f, RadarSize.Medium)]
        [TestCase(39.99f, RadarSize.Medium)]
        [TestCase(40f, RadarSize.Large)]
        public void SizeDependsOnTheWidth(float width, RadarSize expected)
        {
            Assert.AreEqual(expected, RadarRules.SizeOf(width));
        }

        // El reloj de un cliente va un poco por detrás: la edad puede ser negativa.
        [TestCase(-0.1, 1f)]
        [TestCase(0.0, 1f)]
        [TestCase(25.0, 1f)]
        [TestCase(27.5, 0.5f)]
        [TestCase(30.0, 0f)]
        [TestCase(100.0, 0f)]
        public void FadesInItsLastSeconds(double age, float expected)
        {
            Assert.AreEqual(expected, RadarRules.Opacity(age, settings), 0.0001f);
        }

        // Baliza

        [TestCase(99f, true)]
        [TestCase(99.99f, true)]
        [TestCase(100f, false)]
        public void TheBeaconDisappearsAtItsLimit(float difference, bool expected)
        {
            Assert.AreEqual(expected, RadarRules.IsBeaconInRange(520f + difference, 520f, settings), "Por debajo");
            Assert.AreEqual(expected, RadarRules.IsBeaconInRange(520f - difference, 520f, settings), "Por encima");
        }
    }
}
