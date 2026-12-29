using NUnit.Framework;
using Submarine.Player;
using Submarine.UI;
using UnityEditor;

namespace Submarine.Piloting.Tests
{
    /// <summary>Con los datos reales.</summary>
    public sealed class PressureTests
    {
        // Exacto en binario: la suma no arrastra error.
        const float Step = 0.125f;

        DamageSettings settings;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            settings = AssetDatabase.LoadAssetAtPath<DamageSettings>("Assets/_Game/Settings/DamageSettings.asset");
        }

        [Test]
        public void TheAssetHasTheAgreedValues()
        {
            Assert.AreEqual(15f, settings.PressureInterval);
            Assert.AreEqual(5f, settings.PressureMargin);
            Assert.AreEqual(5f, settings.PressureDamage);
            Assert.AreEqual(5f, settings.PressureDamagePerHundred);
            Assert.AreEqual(50f, settings.PressureMetersPerRow);
            Assert.AreEqual(50f, settings.LimitWarning);
            Assert.AreEqual(10f, settings.LimitWarningReset);
        }

        [Test]
        public void HitsEveryInterval()
        {
            var clock = new PressureClock();
            Assert.AreEqual(0, CountHits(ref clock, 20f, 14.875f));
            Assert.AreEqual(1, CountHits(ref clock, 20f, Step));
            Assert.AreEqual(15f, clock.SecondsLeft(settings));
            Assert.AreEqual(4, CountHits(ref clock, 20f, 60f));
        }

        [Test]
        public void TheMarginDoesNotCount()
        {
            var clock = new PressureClock();
            Assert.AreEqual(0, CountHits(ref clock, 5f, 60f));
            Assert.AreEqual(15f, clock.SecondsLeft(settings));
        }

        [Test]
        public void AShortExitKeepsTheCount()
        {
            var clock = new PressureClock();
            CountHits(ref clock, 20f, 10f);
            CountHits(ref clock, 0f, 14.875f);
            Assert.AreEqual(5f, clock.SecondsLeft(settings));

            // La vuelta corta la calma: hacen falta otros 15 s seguidos.
            CountHits(ref clock, 20f, 1f);
            CountHits(ref clock, 0f, 14.875f);
            Assert.AreEqual(4f, clock.SecondsLeft(settings));
            CountHits(ref clock, 0f, Step);
            Assert.AreEqual(15f, clock.SecondsLeft(settings));
        }

        // Los golpes que aguanta el casco entero, según las mecánicas.
        [TestCase(20f, 6f, 17)]
        [TestCase(50f, 7.5f, 14)]
        [TestCase(100f, 10f, 10)]
        [TestCase(200f, 15f, 7)]
        public void TheDamageGrowsWithTheExcess(float excess, float loss, int hits)
        {
            Assert.AreEqual(loss, DamageRules.PressureLossOf(excess, settings), 0.001f);
            Assert.AreEqual(hits, UnityEngine.Mathf.CeilToInt(settings.MaxHull / DamageRules.PressureLossOf(excess, settings)));
        }

        // Con esta tirada, cada fila da un nivel distinto del de su vecina, o casi.
        [TestCase(6f, 0.5, 1)]
        [TestCase(49.9f, 0.5, 1)]
        [TestCase(50f, 0.5, 2)]
        [TestCase(99.9f, 0.7, 2)]
        [TestCase(100f, 0.7, 3)]
        [TestCase(149.9f, 0.1, 1)]
        [TestCase(150f, 0.1, 2)]
        [TestCase(900f, 0.5, 3)]
        public void TheFaultIsWorseWithMoreExcess(float excess, double roll, int level)
        {
            Assert.AreEqual(level, DamageRules.PressureLevelOf(excess, roll, settings));
        }

        [Test]
        public void TheNoticeRoundsLikeTheHull()
        {
            var notice = new CrewNotice { Kind = CrewNoticeKind.Pressure, HullLoss = 7.5f };
            Assert.AreEqual("La presión rompe el casco: 8 de vida", StoreText.Notice(notice));
        }

        [Test]
        public void TheWarningsShowTheLimit()
        {
            Assert.AreEqual("Límite del casco: 500 m", ExpeditionHudText.LimitNear(500f));
            Assert.AreEqual("¡Presión! Golpe en 12 s", ExpeditionHudText.Pressure(12));
            Assert.AreEqual("Submarino: 470 m · Límite: 1000 m", DiveHudText.DepthNearLimit(470, 1000f));
        }

        // Los límites de cada lado del periscopio son los mismos, al revés.
        [Test]
        public void ThePeriscopeSidesMirror()
        {
            var vessel = AssetDatabase.LoadAssetAtPath<VesselSettings>("Assets/_Game/Settings/VesselSettings.asset");
            Assert.AreEqual(new UnityEngine.Vector2(-80f, 20f), vessel.PeriscopePitch(isBelow: false));
            Assert.AreEqual(new UnityEngine.Vector2(-20f, 80f), vessel.PeriscopePitch(isBelow: true));
            Assert.AreEqual(1.9f, vessel.PeriscopeEye(isBelow: false).y);
            Assert.AreEqual(-1.9f, vessel.PeriscopeEye(isBelow: true).y);
            Assert.Less(1.9f, vessel.HullSize.y / 2f);
        }

        int CountHits(ref PressureClock clock, float excess, float seconds)
        {
            var hits = 0;
            for (var time = 0f; time < seconds; time += Step)
            {
                if (clock.Step(excess, Step, settings))
                {
                    hits++;
                }
            }

            return hits;
        }
    }
}
