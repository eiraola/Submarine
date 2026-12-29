using System.Reflection;
using NUnit.Framework;
using Submarine.Fauna;
using Submarine.Player;
using Submarine.UI;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Submarine.Piloting.Tests
{
    public sealed class ChargeTests
    {
        const double Start = 100d;

        // Metros por segundo y metros, los del tiburón. La embestida va hacia +Z.
        const float Speed = 9f;
        const float Length = 24f;

        static readonly Vector3 From = new Vector3(0f, -200f, 0f);

        FishBehavior shark;
        DiverSettings diver;
        GameObject player;

        [SetUp]
        public void SetUp()
        {
            shark = AssetDatabase.LoadAssetAtPath<FishBehavior>("Assets/_Game/Settings/SharkBehavior.asset");
            diver = AssetDatabase.LoadAssetAtPath<DiverSettings>("Assets/_Game/Settings/DiverSettings.asset");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(player);

        static FishEntry CreateCharge(byte number = 1, double start = Start, float length = Length) => new FishEntry
        {
            StartTime = start,
            From = From,
            To = From + Vector3.forward * length,
            Duration = length / Speed,
            Id = 7,
            State = FishState.Charge,
            Charge = number,
            Species = FaunaField.Shark
        };

        /// <summary>El centro del jugador a estos metros por delante del morro al empezar.</summary>
        Vector3 Ahead(float distance) => From + Vector3.forward * (shark.Nose + distance);

        /// <summary>Nada hacia un lado desde ese momento, con el arranque del juego.</summary>
        /// <param name="delay">Segundos desde que empieza la embestida. Negativo si ya nadaba: el tiburón apunta a donde está al empezar.</param>
        /// <param name="direction">De longitud 1.</param>
        /// <returns>Metros a la línea al pasar el morro. Null si no llega a pasar.</returns>
        float? Charge(FishEntry leg, Vector3 body, float fps, float delay, Vector3 direction)
        {
            var tracker = new ChargeTracker();
            var velocity = delay < 0f ? diver.SuitSwimSpeeds[0] : 0f;
            float? passed = null;
            var frame = 1f / fps;
            for (var time = 0f; time < leg.Duration + 1f; time += frame)
            {
                // El fotograma anterior ya ha nadado hasta ahora. Al empezar aún no se ha movido.
                if (time > 0f && time - frame > delay - frame / 2f)
                {
                    velocity = Mathf.MoveTowards(velocity, diver.SuitSwimSpeeds[0], diver.SwimAcceleration * frame);
                    body += direction * (velocity * frame);
                }

                if (tracker.TryPass(leg, leg.StartTime + time, shark.Nose, body, out var distance))
                {
                    Assert.IsNull(passed, "Se ha medido dos veces");
                    passed = distance;
                }
            }

            return passed;
        }

        // Esquivar. A 12 m tarda 1,33 s.

        [TestCase(-1f, 3.3f, false, 20f, TestName = "Ya nadaba de lado, a 20 FPS")]
        [TestCase(-1f, 3.3f, false, 144f, TestName = "Ya nadaba de lado, a 144 FPS")]
        [TestCase(0.3f, 2f, false, 20f, TestName = "Reacciona a los 0,3 s, a 20 FPS")]
        [TestCase(0.3f, 2f, false, 144f, TestName = "Reacciona a los 0,3 s, a 144 FPS")]
        [TestCase(100f, 0f, true, 20f, TestName = "Quieto, a 20 FPS")]
        [TestCase(100f, 0f, true, 144f, TestName = "Quieto, a 144 FPS")]
        public void DodgesBySwimmingSideways(float delay, float expected, bool isHit, float fps)
        {
            foreach (var side in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down })
            {
                var distance = Charge(CreateCharge(), Ahead(12f), fps, delay, side);
                Assert.IsNotNull(distance);

                // Un fotograma de nado a 20 FPS son 0,125 m.
                Assert.AreEqual(expected, distance.Value, 0.15f);
                Assert.AreEqual(isHit, distance.Value < shark.HitDistance);
            }
        }

        // El límite: un poco antes esquiva y un poco después no.
        [TestCase(20f)]
        [TestCase(144f)]
        public void ReactingAtSixTenthsIsTheLimit(float fps)
        {
            Assert.AreEqual(shark.HitDistance, Charge(CreateCharge(), Ahead(12f), fps, 0.6f, Vector3.right).Value, 0.15f);
            Assert.Greater(Charge(CreateCharge(), Ahead(12f), fps, 0.5f, Vector3.right).Value, shark.HitDistance);
            Assert.Less(Charge(CreateCharge(), Ahead(12f), fps, 0.7f, Vector3.right).Value, shark.HitDistance);
        }

        [TestCase(20f)]
        [TestCase(144f)]
        public void SwimmingAlongTheLineIsAHit(float fps)
        {
            Assert.AreEqual(0f, Charge(CreateCharge(), Ahead(12f), fps, -1f, Vector3.forward).Value, 0.001f);
            Assert.AreEqual(0f, Charge(CreateCharge(), Ahead(12f), fps, -1f, Vector3.back).Value, 0.001f);
        }

        // El punto de paso se calcula entre fotogramas.
        [Test]
        public void MeasuresWhereThePlayerWasWhenTheNosePassed()
        {
            var tracker = new ChargeTracker();
            var leg = CreateCharge();
            Assert.IsFalse(tracker.TryPass(leg, Start, shark.Nose, Ahead(4.5f), out _));
            Assert.IsTrue(tracker.TryPass(leg, Start + 1d, shark.Nose, Ahead(4.5f) + Vector3.right * 2f, out var distance));
            Assert.AreEqual(1f, distance, 0.001f);
        }

        // Final

        [TestCase(20f)]
        [TestCase(144f)]
        public void ChargeCutShortDoesNotReach(float fps)
        {
            Assert.IsNull(Charge(CreateCharge(length: 8f), Ahead(12f), fps, 100f, Vector3.right));

            // Tampoco si se acerca cuando ya ha parado.
            Assert.IsNull(Charge(CreateCharge(length: 8f), Ahead(9.5f), fps, 1f, Vector3.back));
        }

        [Test]
        public void WhoIsAlreadyBehindTheNoseIsNotHit()
        {
            Assert.IsNull(Charge(CreateCharge(), Ahead(-0.5f), 144f, 100f, Vector3.right));
        }

        [Test]
        public void EachChargeIsMeasured()
        {
            var tracker = new ChargeTracker();
            foreach (var start in new[] { Start, Start + 20d })
            {
                var leg = CreateCharge(start: start);
                Assert.IsFalse(tracker.TryPass(leg, start, shark.Nose, Ahead(12f), out _));
                Assert.IsTrue(tracker.TryPass(leg, start + 2d, shark.Nose, Ahead(12f), out _));
                Assert.IsFalse(tracker.TryPass(leg, start + 2.1d, shark.Nose, Ahead(12f), out _));
            }
        }

        // Lo que comprueba el anfitrión

        [Test]
        public void OnlyTheLastChargeCounts()
        {
            var log = new ChargeLog();
            log.Record(CreateCharge());
            Assert.IsTrue(log.TryFind(7, 1, Start + 1d, out var leg));
            Assert.IsTrue(leg.Equals(CreateCharge()));
            Assert.IsFalse(log.TryFind(8, 1, Start + 1d, out _));

            log.Record(CreateCharge(2, Start + 20d));
            Assert.IsFalse(log.TryFind(7, 1, Start + 20.5d, out _));
            Assert.IsTrue(log.TryFind(7, 2, Start + 20.5d, out _));
        }

        [Test]
        public void ChargeIsForgottenOneSecondAfterItEnds()
        {
            var log = new ChargeLog();
            log.Record(CreateCharge());
            var end = CreateCharge().EndTime;
            Assert.IsTrue(log.TryFind(7, 1, end + 0.9d, out _));
            Assert.IsFalse(log.TryFind(7, 1, end + 1.1d, out _));
        }

        [Test]
        public void ChargeHitsOnlyOnce()
        {
            var log = new ChargeLog();
            log.Record(CreateCharge());
            log.Forget(7);
            Assert.IsFalse(log.TryFind(7, 1, Start + 1d, out _));

            log.Record(CreateCharge(2, Start + 20d));
            Assert.IsTrue(log.TryFind(7, 2, Start + 21d, out _));
        }

        [TestCase(true, false, true, false, false, true, TestName = "Nadando")]
        [TestCase(false, false, true, false, false, false, TestName = "Muerto")]
        [TestCase(true, true, true, false, false, false, TestName = "A bordo")]
        [TestCase(true, false, false, false, false, false, TestName = "En el muelle")]
        [TestCase(true, false, true, true, false, false, TestName = "Con un traslado en curso")]
        [TestCase(true, false, true, false, true, false, TestName = "Protegido")]
        public void KnowsWhoCanBeHit(bool isAlive, bool isAboard, bool isInWater, bool isArriving, bool isProtected, bool expected)
        {
            Assert.AreEqual(expected, FaunaRules.CanBeHit(isAlive, isAboard, isInWater, isArriving, isProtected));
        }

        [Test]
        public void MeasuresTheDistanceToTheWholeChargeWithItsNose()
        {
            var leg = CreateCharge();
            Assert.AreEqual(2f, FaunaRules.DistanceToCharge(leg, shark.Nose, Ahead(12f) + Vector3.up * 2f), 0.001f);
            Assert.AreEqual(3f, FaunaRules.DistanceToCharge(leg, shark.Nose, Ahead(Length + 3f)), 0.001f);
            Assert.AreEqual(5f, FaunaRules.DistanceToCharge(leg, shark.Nose, From + Vector3.back * 5f), 0.001f);
        }

        // La víctima

        [Test]
        public void SharkHitIsTheAgreedOne()
        {
            Assert.AreEqual(1.2f, shark.HitDistance);
            Assert.AreEqual(60f, shark.OxygenLoss);
            Assert.AreEqual(4f, shark.KnockDistance);
            Assert.AreEqual(0.5f, shark.KnockTime);
            Assert.AreEqual(3f, shark.ProtectionTime);
        }

        PlayerVitals CreateVitals()
        {
            player = new GameObject("Player") { hideFlags = HideFlags.HideAndDontSave };
            var vitals = player.AddComponent<PlayerVitals>();
            var suit = player.AddComponent<PlayerSuit>();
            Set(suit, "settings", diver);
            Set(vitals, "settings", diver);
            Set(vitals, "suit", suit);
            vitals.AddOxygen(1f);
            return vitals;
        }

        static void Set(Object target, string field, Object value)
        {
            var fields = new SerializedObject(target);
            fields.FindProperty(field).objectReferenceValue = value;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void HitTakesOxygenAndProtects()
        {
            var vitals = CreateVitals();
            Assert.IsFalse(vitals.IsProtected);
            Assert.IsFalse(vitals.TakeHit(shark.OxygenLoss, shark.ProtectionTime));
            Assert.AreEqual(diver.SuitOxygenTimes[0] - 60f, vitals.Oxygen, 0.001f);
            Assert.IsTrue(vitals.IsProtected);
            Assert.IsFalse(vitals.WasKilledByShark);
        }

        [Test]
        public void ForgetsTheSharkWhenRevived()
        {
            var vitals = CreateVitals();
            var field = typeof(PlayerVitals).GetField("wasKilledByShark", BindingFlags.NonPublic | BindingFlags.Instance);
            ((NetworkVariable<bool>)field.GetValue(vitals)).Value = true;
            vitals.Die();
            Assert.IsTrue(vitals.WasKilledByShark);
            Assert.AreEqual("Un tiburón te ha dejado sin oxígeno", ExpeditionHudText.Death(vitals.WasKilledByShark));

            vitals.Revive();
            Assert.IsFalse(vitals.WasKilledByShark);
            Assert.AreEqual("Te has quedado sin oxígeno", ExpeditionHudText.Death(vitals.WasKilledByShark));
        }
    }
}
