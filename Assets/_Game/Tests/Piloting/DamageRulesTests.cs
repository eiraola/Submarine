using NUnit.Framework;
using UnityEditor;

namespace Submarine.Piloting.Tests
{
    /// <summary>Con los datos reales.</summary>
    public sealed class DamageRulesTests
    {
        const float Tolerance = 0.06f;
        const float ShieldDemand = 4f;

        DamageSettings settings;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            settings = AssetDatabase.LoadAssetAtPath<DamageSettings>("Assets/_Game/Settings/DamageSettings.asset");
        }

        [Test]
        public void TheAssetHasTheAgreedValues()
        {
            Assert.AreEqual(100f, settings.MaxHull);
            Assert.AreEqual(1f, settings.HitWindow);
            Assert.AreEqual(25f, settings.CriticalHull);
            CollectionAssert.AreEqual(new[] { 2, 4, 6 }, settings.FaultEnergy);
            Assert.AreEqual(Fault.MaxLevel, settings.FaultEnergy.Count);
            Assert.AreEqual(3, settings.MinEnergy);
            Assert.AreEqual(4, settings.FaultOdds.Count);
            Assert.AreEqual(2f, settings.StepTime);
            Assert.AreEqual(5, settings.HammerBlows);
            Assert.AreEqual(0.5f, settings.BlowInterval);
            Assert.AreEqual(30f, settings.ToolTimeout);
            Assert.AreEqual(2.5f, settings.Range);
        }

        // km/h, y vida que quita con 0, 3 y 4 unidades en los escudos.
        [TestCase(7f, 0f, 0f, 0f)]
        [TestCase(10f, 2.7f, 1.7f, 1.4f)]
        [TestCase(10.8f, 3.5f, 2.2f, 1.8f)]
        [TestCase(20f, 12.4f, 7.8f, 6.2f)]
        [TestCase(37.5f, 29.5f, 18.4f, 14.7f)]
        [TestCase(50f, 41.6f, 26f, 20.8f)]
        [TestCase(70f, 61.1f, 38.2f, 30.5f)]
        public void TheLossGrowsWithTheSpeedAndDropsWithTheShields(float kmh, float none, float three, float four)
        {
            Assert.AreEqual(none, LossAt(kmh, 0f), Tolerance);
            Assert.AreEqual(three, LossAt(kmh, 3f), Tolerance);
            Assert.AreEqual(four, LossAt(kmh, 4f), Tolerance);
        }

        [Test]
        public void TheSafeSpeedDoesNoDamage() => Assert.AreEqual(0f, DamageRules.ForceOf(2f, settings));

        // Con esta tirada, cada tramo da un nivel distinto del anterior, o ninguno.
        [TestCase(9.99f, 0.5, 0)]
        [TestCase(10f, 0.5, 1)]
        [TestCase(19.99f, 0.5, 1)]
        [TestCase(20f, 0.5, 2)]
        [TestCase(34.99f, 0.7, 2)]
        [TestCase(35f, 0.7, 3)]
        [TestCase(49.99f, 0.1, 1)]
        [TestCase(50f, 0.1, 2)]
        [TestCase(10f, 0.9999999999, 2)]
        [TestCase(50f, 0.0, 2)]
        public void EachRangeStartsAtItsBorder(float loss, double roll, int expected)
        {
            Assert.AreEqual(expected, DamageRules.LevelOf(loss, roll, settings));
        }

        [TestCase(15f, 75f, 25f, 0f)]
        [TestCase(26f, 40f, 45f, 15f)]
        [TestCase(41.6f, 15f, 45f, 40f)]
        [TestCase(61f, 0f, 30f, 70f)]
        public void AThousandRollsMatchTheTable(float loss, float level1, float level2, float level3)
        {
            const int rolls = 1000;
            const float maxError = 5f;
            var random = new System.Random(11);
            var counts = new int[Fault.MaxLevel + 1];
            for (var i = 0; i < rolls; i++)
            {
                counts[DamageRules.LevelOf(loss, random.NextDouble(), settings)]++;
            }

            Assert.AreEqual(0, counts[0]);
            Assert.AreEqual(level1, counts[1] * 100f / rolls, maxError);
            Assert.AreEqual(level2, counts[2] * 100f / rolls, maxError);
            Assert.AreEqual(level3, counts[3] * 100f / rolls, maxError);
        }

        [Test]
        public void WithTheSameRollMoreDamageNeverGivesALowerLevel()
        {
            for (var roll = 0.0; roll < 1.0; roll += 0.005)
            {
                var last = 0;
                for (var loss = 0f; loss <= 100f; loss += 0.5f)
                {
                    var level = DamageRules.LevelOf(loss, roll, settings);
                    Assert.GreaterOrEqual(level, last, $"Tirada {roll}, pérdida {loss}");
                    last = level;
                }
            }
        }

        float LossAt(float kmh, float shieldUnits)
        {
            var force = DamageRules.ForceOf(kmh / VesselSettings.KmhPerMetersPerSecond, settings);
            return DamageRules.LossOf(force, shieldUnits / ShieldDemand, settings);
        }
    }
}
