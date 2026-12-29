using System.Collections.Generic;
using NUnit.Framework;
using Submarine.Fauna;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    /// <summary>A qué acierta un arpón y qué le pasa al grupo.</summary>
    public sealed class HarpoonTests
    {
        const float Tolerance = 0.001f;

        static readonly Vector3 Start = new Vector3(0f, -50f, 0f);

        readonly List<FishBrain> brains = new List<FishBrain>();

        FishBehavior tuna;
        FaunaWorld world;
        FishBrain shoal;

        [SetUp]
        public void SetUp()
        {
            tuna = AssetDatabase.LoadAssetAtPath<FishBehavior>("Assets/_Game/Settings/TunaBehavior.asset");
            world = new FaunaWorld(new FishPaths(default, default), brains) { Now = 100d, Hull = new Vector3(0f, -50f, 1000f) };
            shoal = new FishBrain(tuna, world);
            shoal.Reset(new FishEntry { StartTime = 100d, TargetId = Seat.Nobody, From = Start, To = Start, Id = 7 },
                new FaunaLayer(0f, 97f, 82f, 93f, 10f, 500f, new Vector2[0], new SharkTier[0]));
            brains.Add(shoal);
        }

        [TearDown]
        public void TearDown()
        {
            shoal.Dispose();
            brains.Clear();
        }

        void Run(double seconds)
        {
            for (var end = world.Now + seconds; world.Now < end; world.Now += 0.02)
            {
                shoal.Decide();
            }
        }

        // Un disparo de 10 m hacia +Z y un pez de 2,5 m de largo, por el centro de cada caso.
        [TestCase(0.3f, 0f, 5f, 0f, 0.3f, 0.5f, TestName = "De lado a la línea, el centro")]
        [TestCase(1.5f, 0f, 5f, 90f, 0.25f, 0.5f, TestName = "La cola, con el centro a 1,5 m")]
        [TestCase(0f, 0.5f, 5f, 0f, 0.5f, -1f, TestName = "Paralelo")]
        [TestCase(0f, 0f, 12f, 0f, 0.75f, 1f, TestName = "Más allá del final")]
        [TestCase(0f, 0f, -3f, 0f, 1.75f, 0f, TestName = "Detrás")]
        public void MeasuresToTheWholeFish(float x, float y, float z, float yaw, float distance, float along)
        {
            var center = new Vector3(x, y, z);
            var toNose = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 1.25f;
            Assert.AreEqual(distance, FaunaRules.SegmentDistance(Vector3.zero, Vector3.forward * 10f, center - toNose, center + toNose, out var part), Tolerance);
            if (along >= 0f && yaw != 0f || along == 0f || along == 1f)
            {
                Assert.AreEqual(along, part, Tolerance);
            }
        }

        [Test]
        public void AShotThatDoesNotMoveIsAPoint()
        {
            Assert.AreEqual(2f, FaunaRules.SegmentDistance(Vector3.zero, Vector3.zero, new Vector3(-1f, 2f, 0f), new Vector3(1f, 2f, 0f), out _), Tolerance);
        }

        [TestCase(0f, 10f, true)]
        [TestCase(4.6f, 10f, true)]
        [TestCase(4.7f, 10f, false)]
        [TestCase(0f, 24.6f, true)]
        [TestCase(0f, 24.7f, false)]
        [TestCase(0f, -4.7f, false)]
        public void TheHostAcceptsOnlyFishOnTheShot(float side, float ahead, bool expected)
        {
            var fish = Start + new Vector3(side, 0f, ahead);
            Assert.AreEqual(expected, FaunaRules.IsOnShot(fish, Start, Vector3.forward, 20f, 4.65f));
        }

        [Test]
        public void AnInvalidShotIsRejected()
        {
            Assert.IsFalse(FaunaRules.IsOnShot(Start, Start, new Vector3(float.NaN, 0f, 0f), 20f, 4.65f));
        }

        [Test]
        public void TheRowSaysWhichFishAreGone()
        {
            var before = shoal.Entry;
            shoal.Remove(1);
            Assert.IsTrue(shoal.Entry.IsGone(1));
            Assert.IsFalse(shoal.Entry.IsGone(0));
            Assert.IsFalse(shoal.Entry.Equals(before));
            Assert.IsFalse(shoal.Entry.IsEmpty(tuna.GroupSize));
            for (var i = 0; i < tuna.GroupSize; i++)
            {
                shoal.Remove(i);
            }

            Assert.IsTrue(shoal.Entry.IsEmpty(tuna.GroupSize));
        }

        [Test]
        public void NewLegsRememberWhoIsGone()
        {
            shoal.Remove(3);
            Run(20);
            Assert.IsTrue(shoal.Entry.IsGone(3));
            shoal.Reset(new FishEntry { StartTime = world.Now, From = Start, To = Start, Id = 8 },
                new FaunaLayer(0f, 97f, 82f, 93f, 10f, 500f, new Vector2[0], new SharkTier[0]));
            Assert.IsFalse(shoal.Entry.IsGone(3));
        }

        [Test]
        public void TheGoneOnesNoticeNobody()
        {
            // Junto al que falta y a más de 6 m de los demás no hay ningún punto: se quitan todos menos uno, el opuesto.
            var near = Start + FaunaRules.FormationOffset(7, 0, world.Now, tuna).normalized * 5f;
            var context = new FishContext(tuna, world);
            context.Reset(shoal.Entry, new FaunaLayer(0f, 97f, 82f, 93f, 10f, 500f, new Vector2[0], new SharkTier[0]));
            var before = context.DistanceTo(near);
            context.Remove(0);
            Assert.Greater(context.DistanceTo(near), before + 0.5f);
        }

        [Test]
        public void TheRestFleeFromTheFisherOnce()
        {
            var fisher = Start + Vector3.right * 15f;
            world.Swimmers.Add(new Swimmer(4, fisher));
            Run(1);
            Assert.AreEqual("Pasear", shoal.Branch.Name);
            shoal.Startle(4);
            Run(0.2);
            Assert.AreEqual("Asustarse", shoal.Branch.Name);
            Assert.AreEqual(FishState.Rush, shoal.Entry.State);
            Assert.Less((shoal.Entry.To - shoal.Entry.From).normalized.x, -0.5f);
            Run(6);
            Assert.AreEqual("Pasear", shoal.Branch.Name);
        }

        [Test]
        public void AReusedShoalIsNotStartled()
        {
            shoal.Startle(4);
            shoal.Reset(shoal.Entry, new FaunaLayer(0f, 97f, 82f, 93f, 10f, 500f, new Vector2[0], new SharkTier[0]));
            Run(0.2);
            Assert.AreEqual("Pasear", shoal.Branch.Name);
        }
    }
}
