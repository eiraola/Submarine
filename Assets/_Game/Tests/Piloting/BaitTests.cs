using System.Collections.Generic;
using NUnit.Framework;
using Submarine.Fauna;
using Submarine.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;
using Random = UnityEngine.Random;

namespace Submarine.Piloting.Tests
{
    /// <summary>El tiburón real ante uno o varios cebos.</summary>
    public sealed class BaitTests
    {
        const double Frame = 0.02;
        const string ToBait = "Ir al cebo";

        static readonly Vector3 Start = new Vector3(0f, -200f, 0f);

        readonly FaunaLayer layer = new FaunaLayer(0f, 97f, 82f, 93f, 10f, 500f, new Vector2[0], new SharkTier[0]);
        readonly List<FishBrain> brains = new List<FishBrain>();

        FaunaWorld world;
        FishBrain shark;
        Random.State random;

        [SetUp]
        public void SetUp()
        {
            random = Random.state;
            Random.InitState(3);
            var species = AssetDatabase.LoadAssetAtPath<FishBehavior>("Assets/_Game/Settings/SharkBehavior.asset");
            world = new FaunaWorld(new FishPaths(default, default), brains) { Now = 100d, Hull = Start + Vector3.back * 200f };
            shark = new FishBrain(species, world);
            shark.Reset(CreateEntry(), layer);
            brains.Add(shark);
        }

        [TearDown]
        public void TearDown()
        {
            shark.Dispose();
            brains.Clear();
            Random.state = random;
        }

        FishEntry CreateEntry() => new FishEntry
        {
            StartTime = world.Now, TargetId = Seat.Nobody, From = Start, To = Start, Id = 7, Species = FaunaField.Shark
        };

        Vector3 Position => shark.Entry.PositionAt(world.Now);

        // Como el anfitrión: los acabados no llegan a los peces.
        void Step()
        {
            world.Baits.RemoveAll(bait => bait.EndTime <= world.Now);
            shark.Decide();
            world.Now += Frame;
        }

        void Run(double seconds)
        {
            for (var end = world.Now + seconds; world.Now < end;)
            {
                Step();
            }
        }

        void RunUntil(FishState state)
        {
            var limit = world.Now + 60d;
            while (shark.Entry.State != state)
            {
                Assert.Less(world.Now, limit, $"no llega a {state}");
                Step();
            }
        }

        void PutSwimmer(Vector3 position)
        {
            world.Swimmers.Clear();
            world.Swimmers.Add(new Swimmer(1, position));
        }

        void PutBait(ushort id, Vector3 position, double seconds = 1000d)
        {
            world.Baits.Add(new BaitEntry { Id = id, Position = position, EndTime = world.Now + seconds });
        }

        [TestCase(39f, true)]
        [TestCase(41f, false)]
        public void ReachesFortyMeters(float distance, bool expected)
        {
            // Sin patrullar antes: decide donde está.
            PutBait(1, Start + Vector3.right * distance);
            Step();
            Assert.AreEqual(expected, shark.Branch.Name == ToBait);
        }

        // El 6, por el círculo de dentro; el 8, por el de fuera.
        [TestCase(6, 4.4f, 5.5f)]
        [TestCase(8, 7.2f, 8.5f)]
        public void CirclesTheBait(int id, float min, float max)
        {
            var entry = CreateEntry();
            entry.Id = (ushort)id;
            shark.Reset(entry, layer);
            var bait = Start + new Vector3(20f, 5f, 0f);
            PutBait(1, bait);
            Run(12);
            var turned = 0f;
            var last = Position - bait;
            for (var i = 0; i < 500; i++)
            {
                Step();
                var offset = Position - bait;
                Assert.That(offset.magnitude, Is.InRange(min, max));
                turned += Vector3.Angle(last, offset);
                last = offset;
            }

            // 40 m en 10 s.
            Assert.Greater(turned, 270f);
        }

        [Test]
        public void StaysInItsWaterUnderAShallowBait()
        {
            var bait = Start + Vector3.up * 180f;
            shark.Reset(new FishEntry { StartTime = world.Now, TargetId = Seat.Nobody, From = Start + Vector3.up * 150f, To = Start + Vector3.up * 150f, Id = 7 }, layer);
            PutBait(1, bait);
            Run(20);
            Assert.AreEqual(ToBait, shark.Branch.Name);
            for (var i = 0; i < 300; i++)
            {
                Step();
                Assert.That(Position.y, Is.InRange(-32f, -30f));
                Assert.Less(new Vector2(Position.x - bait.x, Position.z - bait.z).magnitude, 7f);
            }
        }

        [Test]
        public void LeavesTheSwimmerWhileApproaching()
        {
            Step();
            PutSwimmer(Position + (shark.Entry.To - shark.Entry.From).normalized * 22f);
            Run(0.8);
            Assert.AreEqual("Approach", shark.Action.GetType().Name);
            PutBait(1, Start + Vector3.right * 20f);
            Run(0.2);
            Assert.AreEqual(ToBait, shark.Branch.Name);
            Assert.AreEqual(Seat.Nobody, shark.Target);
            Assert.AreEqual(Seat.Nobody, shark.Entry.TargetId);
            Run(30);
            Assert.AreEqual(0, shark.Entry.Charge);
        }

        [Test]
        public void LeavesTheSwimmerWhileWarning()
        {
            PutSwimmer(Start + Vector3.forward * 16f);
            RunUntil(FishState.Warning);
            PutBait(1, Start + Vector3.right * 20f);
            Run(0.2);
            Assert.AreEqual(ToBait, shark.Branch.Name);
            Assert.AreEqual(FishState.Swim, shark.Entry.State);
            Assert.AreEqual(0, shark.Entry.Charge);
        }

        [Test]
        public void FinishesTheChargeAndThenGoes()
        {
            PutSwimmer(Start + Vector3.forward * 16f);
            RunUntil(FishState.Charge);
            var charge = shark.Entry;
            PutBait(1, Start + Vector3.right * 20f);
            while (world.Now < charge.EndTime)
            {
                Assert.AreEqual(charge, shark.Entry);
                Step();
            }

            Run(0.3);
            Assert.AreEqual(ToBait, shark.Branch.Name);
        }

        [Test]
        public void LeavesAfterTheThirdCharge()
        {
            PutSwimmer(Start + Vector3.forward * 16f);
            while (shark.Entry.Charge < 3)
            {
                Step();
            }

            PutBait(1, Start + Vector3.right * 10f);
            Run(20);
            Assert.AreEqual("Marcharse", shark.Branch.Name);
        }

        [Test]
        public void KeepsItsBaitUntilItEndsAndThenTakesTheOther()
        {
            var first = Start + Vector3.right * 20f;
            PutBait(1, first, 15d);
            PutBait(2, Start + Vector3.left * 30f);
            Run(8);

            // Uno nuevo, más cerca que el suyo.
            PutBait(3, Position);
            Run(6);
            Assert.Less(Vector3.Distance(Position, first), 7f);
            Run(1.5);
            Assert.AreEqual(ToBait, shark.Branch.Name);
            Run(10);
            Assert.Greater(Vector3.Distance(Position, first), 0f);
            Assert.AreEqual(ToBait, shark.Branch.Name);
        }

        [Test]
        public void AfterTheBaitItMustSeeSomeoneAgain()
        {
            PutSwimmer(Start + Vector3.forward * 16f);
            RunUntil(FishState.Charge);
            Run(4);
            PutBait(1, Position + Vector3.right * 15f, 10d);
            Run(9.9);
            Assert.AreEqual(ToBait, shark.Branch.Name);

            // Lo tiene delante, pero tarda medio segundo en verlo.
            Run(0.12);
            PutSwimmer(Position + (shark.Entry.To - shark.Entry.From).normalized * 10f);
            Run(0.4);
            Assert.AreEqual("Patrullar", shark.Branch.Name);
            Assert.AreEqual(1, shark.Entry.Charge);
            RunUntil(FishState.Charge);
            Assert.AreEqual(2, shark.Entry.Charge);
        }

        [Test]
        public void GoesBackToTheDoorItWasProwling()
        {
            var door = Start + Vector3.forward * 20f;
            world.Doors.Add(door);
            Run(10);
            PutBait(1, door + Vector3.right * 15f, 20d);
            Run(1);
            Assert.AreEqual(ToBait, shark.Branch.Name);
            Run(20);
            Assert.AreEqual("Patrullar", shark.Branch.Name);
            Run(60);
            Assert.Less(Vector3.Distance(Position, door), 40f);
        }

        [Test]
        public void SendsFewLegs()
        {
            PutBait(1, Start + Vector3.right * 20f);
            var count = 0;
            var last = shark.Entry;
            for (var i = 0; i < 1000; i++)
            {
                Step();
                count += shark.Entry.Equals(last) ? 0 : 1;
                last = shark.Entry;
            }

            // 20 s.
            Assert.LessOrEqual(count, 25);
        }

        [Test]
        public void DecidingDoesNotAllocate()
        {
            PutBait(1, Start + Vector3.right * 20f);
            void Cycle()
            {
                shark.Reset(CreateEntry(), layer);
                for (var i = 0; i < 1000; i++)
                {
                    shark.Decide();
                    world.Now += Frame;
                }
            }

            Cycle();
            Assert.That(Cycle, Is.Not.AllocatingGCMemory());
        }

        [TestCase(30f, true)]
        [TestCase(10.1f, true)]
        [TestCase(9.9f, true)]
        [TestCase(9.6f, false)]
        [TestCase(0.4f, true)]
        [TestCase(0.1f, false)]
        public void BlinksAtTheEnd(float left, bool expected) => Assert.AreEqual(expected, Baits.IsLit(left, 10f, 0.5f));
    }
}
