using NUnit.Framework;
using Submarine.Player;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    public sealed class SwimTests
    {
        // Mitad de un casco de 4 × 4 × 12 más mitad del nadador.
        static readonly Vector3 Limits = new Vector3(2.3f, 2.9f, 6.3f);
        const float NoCeiling = 1000f;

        [TestCase(0.05f, false, false, TestName = "De pie en el muelle")]
        [TestCase(-1.5f, true, false, TestName = "Cayendo al agua, con los ojos fuera")]
        [TestCase(-2.3f, true, false, TestName = "Flotando, con los ojos fuera")]
        [TestCase(-3f, true, true, TestName = "Sumergido")]
        [TestCase(-250f, true, true, TestName = "En el naufragio")]
        public void KnowsWhereTheWaterIs(float feetHeight, bool isInWater, bool areEyesUnder)
        {
            var feet = new Vector3(3f, feetHeight, -4f);
            Assert.AreEqual(isInWater, Water.IsInWater(feet));
            Assert.AreEqual(areEyesUnder, Water.AreEyesUnder(feet));
        }

        [Test]
        public void InADeepTrenchEverythingButTheCabinIsUnderWater()
        {
            SeaLevel.Height = 590f;
            try
            {
                Assert.IsTrue(Water.AreEyesUnder(new Vector3(0f, 90f, 0f)));
                Assert.IsFalse(Water.IsInWater(Vessel.CabinOrigin));
                Assert.IsFalse(Water.AreEyesUnder(Vessel.CabinOrigin));
            }
            finally
            {
                SeaLevel.Height = 0f;
            }
        }

        [TestCase(2.4f, 0f, 0f)]
        [TestCase(2.3f, 0f, 0f, TestName = "Rozando el costado")]
        [TestCase(0f, -3f, 0f)]
        [TestCase(0f, 0f, 6.4f)]
        [TestCase(2.4f, 3f, 6.4f)]
        public void DoesNotPushThoseOutside(float x, float y, float z)
        {
            Assert.AreEqual(Vector3.zero, Vessel.PushOut(new Vector3(x, y, z), Limits, NoCeiling));
        }

        [TestCase(2f, 0f, 0f, 0.3f, 0f, 0f, TestName = "Estribor")]
        [TestCase(-2f, 0f, 0f, -0.3f, 0f, 0f, TestName = "Babor")]
        [TestCase(0f, 0f, 6f, 0f, 0f, 0.3f, TestName = "Proa")]
        [TestCase(0f, 0f, -6f, 0f, 0f, -0.3f, TestName = "Popa")]
        [TestCase(0f, 2.5f, 0f, 0f, 0.4f, 0f, TestName = "Encima")]
        [TestCase(0f, -2.5f, 0f, 0f, -0.4f, 0f, TestName = "Debajo")]
        [TestCase(2f, 0f, 6.2f, 0f, 0f, 0.1f, TestName = "Esquina: por donde menos entra")]
        public void PushesOutThroughTheNearestSide(float x, float y, float z, float pushX, float pushY, float pushZ)
        {
            AssertPush(new Vector3(pushX, pushY, pushZ), Vessel.PushOut(new Vector3(x, y, z), Limits, NoCeiling));
        }

        [TestCase(0f, 1.8f, 0f, TestName = "Casco en la superficie: no lo saca del agua, sale por el lado")]
        [TestCase(-100f, 0f, 0.4f, TestName = "Casco a 100 m: sale por arriba")]
        public void NeverPushesAboveTheSurface(float hullHeight, float pushX, float pushY)
        {
            var ceiling = Water.FloatingFeet + 0.9f - hullHeight;
            AssertPush(new Vector3(pushX, pushY, 0f), Vessel.PushOut(new Vector3(0.5f, 2.5f, 0f), Limits, ceiling));
        }

        static void AssertPush(Vector3 expected, Vector3 actual)
        {
            Assert.Less(Vector3.Distance(expected, actual), 0.0001f, $"Esperado {expected}, obtenido {actual}");
        }
    }
}
