using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Submarine.Fauna;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;
using Random = UnityEngine.Random;

namespace Submarine.Piloting.Tests
{
    public sealed class SharkBrainTests
    {
        const double Frame = 0.02;

        // Sin uso en el juego: las paredes de aquí no se mezclan con la escena abierta.
        const int WallLayer = 31;

        static readonly Vector3 Start = new Vector3(0f, -200f, 0f);

        readonly FaunaLayer layer = new FaunaLayer(0f, 97f, 82f, 93f, 10f, 500f, new Vector2[0], new SharkTier[0]);
        readonly List<FishBrain> brains = new List<FishBrain>();
        readonly List<GameObject> walls = new List<GameObject>();

        FishBehavior species;
        FaunaWorld world;
        FishBrain shark;
        Random.State random;

        [SetUp]
        public void SetUp()
        {
            random = Random.state;
            Random.InitState(3);
            species = AssetDatabase.LoadAssetAtPath<FishBehavior>("Assets/_Game/Settings/SharkBehavior.asset");
            world = new FaunaWorld(new FishPaths(1 << WallLayer, 1 << WallLayer), brains) { Now = 100d, Hull = Start };
            shark = CreateShark(7, Start);
        }

        [TearDown]
        public void TearDown()
        {
            brains.ForEach(brain => brain.Dispose());
            walls.ForEach(Object.DestroyImmediate);
            brains.Clear();
            walls.Clear();
            Random.state = random;
        }

        static FishEntry CreateEntry(ushort id, Vector3 position, double now) => new FishEntry
        {
            StartTime = now,
            TargetId = Seat.Nobody,
            From = position,
            To = position,
            Id = id,
            Species = FaunaField.Shark
        };

        // Mira hacia +Z.
        FishBrain CreateShark(ushort id, Vector3 position)
        {
            var brain = new FishBrain(species, world);
            brain.Reset(CreateEntry(id, position, world.Now), layer);
            brains.Add(brain);
            return brain;
        }

        void PutSwimmer(ulong id, Vector3 position)
        {
            world.Swimmers.RemoveAll(swimmer => swimmer.Id == id);
            world.Swimmers.Add(new Swimmer(id, position));
        }

        void PutWall(Vector3 center, Vector3 size)
        {
            var wall = new GameObject("Wall") { layer = WallLayer, hideFlags = HideFlags.HideAndDontSave };
            wall.transform.position = center;
            wall.AddComponent<BoxCollider>().size = size;
            walls.Add(wall);
            Physics.SyncTransforms();
        }

        void Step()
        {
            brains.ForEach(brain => brain.Decide());
            world.Now += Frame;
        }

        void Run(double seconds)
        {
            for (var end = world.Now + seconds; world.Now < end;)
            {
                Step();
            }
        }

        /// <returns>Los segundos que ha tardado en verse así.</returns>
        double RunUntil(FishState state, double limit = 60d)
        {
            var start = world.Now;
            while (shark.Entry.State != state)
            {
                Assert.Less(world.Now, start + limit, $"no llega a {state}");
                Step();
            }

            return world.Now - start;
        }

        string Doing => shark.Action?.GetType().Name;

        float NoseDistance(Vector3 point) => Vector3.Distance(shark.Entry.PositionAt(world.Now), point) - species.Nose;

        // Lo que ve

        static Vector3 At(float distance, float angle) => Start + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;

        [TestCase(24.9f, 0f, true)]
        [TestCase(25.1f, 0f, false)]
        [TestCase(20f, 59f, true)]
        [TestCase(20f, -59f, true)]
        [TestCase(20f, 61f, false)]
        [TestCase(5.9f, 180f, true)]
        [TestCase(6.1f, 180f, false)]
        public void SeesAheadAndNoticesNearby(float distance, float angle, bool expected)
        {
            PutSwimmer(1, At(distance, angle));
            Assert.AreEqual(expected, SeesAfter(0.7));
        }

        /// <summary>Un punto delante del tiburón, que ya patrulla y no gira en 10 s.</summary>
        Vector3 Ahead(FishBrain brain, float distance, float angle)
        {
            Step();
            var course = Quaternion.LookRotation(brain.Entry.To - brain.Entry.From) * Quaternion.Euler(0f, angle, 0f);
            return brain.Entry.PositionAt(world.Now) + course * Vector3.forward * distance;
        }

        // Quieto: patrullando giraría.
        bool SeesAfter(double seconds)
        {
            var condition = new SeesSwimmer();
            var fish = new FishContext(species, world);
            fish.Reset(CreateEntry(20, Start, world.Now), layer);
            var isMet = false;
            for (var time = 0d; time < seconds; time += 0.1)
            {
                fish.BeginDecision();
                isMet = condition.IsMet(fish);
                world.Now += 0.1;
            }

            return isMet;
        }

        [Test]
        public void NeedsHalfASecondInARow()
        {
            PutSwimmer(1, At(20f, 0f));
            Assert.IsFalse(SeesAfter(0.4));

            var condition = new SeesSwimmer();
            var fish = new FishContext(species, world);
            fish.Reset(CreateEntry(20, Start, world.Now), layer);
            fish.BeginDecision();
            Assert.IsFalse(condition.IsMet(fish));

            // Hace otra cosa un rato: al volver a mirar empieza de cero.
            world.Now += 3d;
            fish.BeginDecision();
            fish.BeginDecision();
            Assert.IsFalse(condition.IsMet(fish));
            world.Now += 0.5;
            fish.BeginDecision();
            Assert.IsTrue(condition.IsMet(fish));
            Assert.AreEqual(1ul, fish.Target);
        }

        [Test]
        public void WallsHideTheSwimmer()
        {
            PutSwimmer(1, At(15f, 0f));
            PutWall(At(8f, 0f), new Vector3(10f, 10f, 1f));
            Assert.IsFalse(SeesAfter(1));
        }

        [Test]
        public void DoesNotSeeAboveItsWater()
        {
            shark.Reset(CreateEntry(7, new Vector3(0f, -33f, 0f), world.Now), layer);
            PutSwimmer(1, new Vector3(0f, -29f, 0f));
            Run(1);
            Assert.AreEqual("Patrullar", shark.Branch.Name);
        }

        // A quién elige

        [Test]
        public void ChoosesTheNearest()
        {
            var near = Ahead(shark, 20f, -10f);
            PutSwimmer(1, Ahead(shark, 24f, 10f));
            PutSwimmer(2, near);
            Run(0.7);
            Assert.AreEqual(2ul, shark.Target);
            Assert.AreEqual(2ul, shark.Entry.TargetId);
        }

        [Test]
        public void TwoSharksNeverChaseTheSame()
        {
            var other = CreateShark(8, Start + Vector3.right * 3f);
            PutSwimmer(1, At(20f, 0f));
            for (var i = 0; i < 1500; i++)
            {
                Step();
                Assert.IsTrue(shark.Target == Seat.Nobody || shark.Target != other.Target);
            }

            PutSwimmer(2, At(20f, 5f));
            Run(1);
            Assert.IsTrue(brains.Any(brain => brain.Target != Seat.Nobody));
        }

        [Test]
        public void SecondSharkTakesTheNextOne()
        {
            // Los dos notan a los dos sin mirar. El otro decide antes.
            var other = CreateShark(8, Start);
            brains.Reverse();
            PutSwimmer(1, At(4f, 0f));
            PutSwimmer(2, At(5f, 90f));
            Run(0.7);
            Assert.AreEqual(1ul, other.Target);
            Assert.AreEqual(2ul, shark.Target);
        }

        // Ataque

        [Test]
        public void WarnsAtTwelveMetersFromItsNoseAndChargesStraight()
        {
            var swimmer = At(24f, 0f);
            PutSwimmer(1, swimmer);
            RunUntil(FishState.Warning);
            Assert.AreEqual(12f, NoseDistance(swimmer), 0.5f);
            Assert.AreEqual(shark.Entry.From, shark.Entry.To);

            // El aviso dura 1,2 s y la embestida sale de él sin hueco.
            Assert.AreEqual(1.2, RunUntil(FishState.Charge), 0.05);
            var leg = shark.Entry;
            Assert.AreEqual(1, leg.Charge);
            Assert.AreEqual(24f, Vector3.Distance(leg.From, leg.To), 0.01f);
            Assert.AreEqual(24f / 9f, leg.Duration, 0.01f);
            Assert.Less(Vector3.Angle(swimmer - leg.From, leg.To - leg.From), 0.1f);

            // Aunque se aparte, no corrige.
            PutSwimmer(1, swimmer + Vector3.right * 4f);
            Run(2.5);
            Assert.IsTrue(shark.Entry.Equals(leg));
        }

        [Test]
        public void WarnsTheFullTimeEvenIfTheHullCutsItsLeg()
        {
            PutSwimmer(1, At(20f, 0f));
            RunUntil(FishState.Warning);
            var warning = shark.Entry;
            world.Hull = warning.From;
            world.HullSize = new Vector3(4f, 4f, 12f);
            Assert.AreEqual(1.2, RunUntil(FishState.Charge), 0.05);
        }

        [Test]
        public void ApproachForgetsWhereThePreviousTargetWas()
        {
            var approach = new Approach();
            var fish = new FishContext(species, world);
            fish.Reset(CreateEntry(20, Start, world.Now), layer);
            PutSwimmer(1, At(20f, -90f));
            fish.Target = 1;
            approach.Begin(fish);
            approach.Tick(fish);

            // Otro pez, que no ve a su objetivo desde el principio.
            fish.Reset(CreateEntry(21, Start, world.Now), layer);
            var target = At(20f, 90f);
            PutSwimmer(2, target);
            PutWall(target, Vector3.one * 4f);
            fish.Target = 2;
            approach.Begin(fish);
            approach.Tick(fish);
            Assert.Less(Vector3.Angle(target - Start, fish.Entry.To - fish.Entry.From), 0.1f);
        }

        [Test]
        public void ChargeAimsWhereTheSwimmerIsWhenItStarts()
        {
            PutSwimmer(1, At(20f, 0f));
            RunUntil(FishState.Warning);
            var moved = At(20f, 0f) + Vector3.right * 3f;
            PutSwimmer(1, moved);
            RunUntil(FishState.Charge);
            Assert.Less(Vector3.Angle(moved - shark.Entry.From, shark.Entry.To - shark.Entry.From), 0.1f);
        }

        [Test]
        public void BacksOffWhenTooClose()
        {
            var swimmer = At(4f, 0f);
            PutSwimmer(1, swimmer);
            RunUntil(FishState.Warning);
            Assert.AreEqual(12f, NoseDistance(swimmer), 0.5f);
        }

        [Test]
        public void ChargeStopsWithItsNoseOnTheWall()
        {
            var swimmer = At(14f, 0f);
            PutSwimmer(1, swimmer);
            RunUntil(FishState.Warning);
            PutWall(swimmer + Vector3.forward * 3f, new Vector3(20f, 20f, 1f));
            RunUntil(FishState.Charge);
            var leg = shark.Entry;
            var nose = leg.To + (leg.To - leg.From).normalized * species.Nose;
            Assert.AreEqual(swimmer.z + 2.5f - 0.3f, nose.z, 0.1f);
        }

        // El jugador, a 0,38 m del centro a la pared: su radio y el margen de su cuerpo.
        [TestCase(20f, 0f, true, TestName = "Pared justo detrás del jugador, a 20 FPS")]
        [TestCase(144f, 0f, true, TestName = "Pared justo detrás del jugador, a 144 FPS")]
        [TestCase(20f, 45f, true, TestName = "Pared inclinada detrás del jugador")]
        [TestCase(20f, 180f, false, TestName = "Pared fina entre el tiburón y el jugador")]
        public void ChargeCutByAWallHitsOnlyInFrontOfIt(float fps, float wallAngle, bool isHit)
        {
            const float Thickness = 0.1f;

            var swimmer = At(14f, 0f);
            PutSwimmer(1, swimmer);
            RunUntil(FishState.Warning);
            var toWall = Quaternion.Euler(wallAngle, 0f, 0f) * Vector3.forward;
            PutWall(swimmer + toWall * (0.38f + Thickness / 2f), new Vector3(20f, 20f, Thickness));
            walls[0].transform.rotation = Quaternion.LookRotation(toWall);
            Physics.SyncTransforms();
            RunUntil(FishState.Charge);

            // Como en el juego: el último fotograma cae ya después del final.
            var leg = shark.Entry;
            var tracker = new ChargeTracker();
            var isPassed = false;
            var distance = 0f;
            for (var time = leg.StartTime; !isPassed && time < leg.EndTime + 1d / fps; time += 1d / fps)
            {
                isPassed = tracker.TryPass(leg, time, species.Nose, swimmer, out distance);
            }

            Assert.AreEqual(isHit, isPassed && distance < species.HitDistance);
        }

        // Al descansar necesita más hueco que al embestir.
        [Test]
        public void TurnsBackFromTheWallBeforeSwimmingAway()
        {
            var swimmer = At(14f, 0f);
            PutSwimmer(1, swimmer);
            RunUntil(FishState.Warning);
            PutWall(swimmer + Vector3.forward * 3f, new Vector3(20f, 20f, 1f));
            var face = swimmer.z + 2.5f;
            RunUntil(FishState.Charge);
            var charge = shark.Entry;
            RunUntil(FishState.Swim);
            Assert.AreEqual("SwimAway", Doing);
            Assert.Less(Vector3.Angle(charge.From - charge.To, shark.Entry.To - shark.Entry.From), 0.1f);
            Assert.LessOrEqual(shark.Entry.To.z, face - species.Radius);

            for (var i = 0; i < 350; i++)
            {
                Step();
                Assert.LessOrEqual(shark.Entry.To.z, face - 0.3f);
            }
        }

        [Test]
        public void RestsEightSecondsAndAttacksAgainWithoutLooking()
        {
            var swimmer = At(20f, 0f);
            PutSwimmer(1, swimmer);
            RunUntil(FishState.Charge);
            RunUntil(FishState.Swim);
            Assert.AreEqual("SwimAway", Doing);
            Assert.AreEqual(1ul, shark.Target);

            Run(7.9);
            Assert.AreEqual("SwimAway", Doing);
            Assert.AreEqual(20f, Vector3.Distance(shark.Entry.PositionAt(world.Now), swimmer), 1f);

            // De espaldas a él. Sin descanso tardaría 0,5 s y necesitaría el ángulo.
            Run(0.3);
            Assert.AreEqual("Approach", Doing);
        }

        [Test]
        public void ChargesThreeTimesAndLeaves()
        {
            var swimmer = At(20f, 0f);
            PutSwimmer(1, swimmer);
            for (var charge = 1; charge <= 3; charge++)
            {
                RunUntil(FishState.Charge);
                Assert.AreEqual(charge, shark.Entry.Charge);
                RunUntil(FishState.Swim);
            }

            Run(8.3);
            Assert.AreEqual("Marcharse", shark.Branch.Name);
            for (var i = 0; i < 1000; i++)
            {
                Step();
                Assert.AreEqual(FishState.Swim, shark.Entry.State);
            }

            Assert.Greater(Vector3.Distance(shark.Entry.PositionAt(world.Now), swimmer), 65f);
        }

        // Perderlo

        [Test]
        public void ForgetsWhoDiesButKeepsTheCount()
        {
            PutSwimmer(1, At(20f, 0f));
            RunUntil(FishState.Charge);
            RunUntil(FishState.Swim);
            RunUntil(FishState.Warning);
            world.Swimmers.Clear();
            Run(0.3);
            Assert.AreEqual("Patrullar", shark.Branch.Name);
            Assert.AreEqual(Seat.Nobody, shark.Target);
            Assert.AreEqual(Seat.Nobody, shark.Entry.TargetId);
            Assert.AreEqual(1, shark.Entry.Charge);
        }

        [Test]
        public void FinishesTheChargeAndTheRestWithoutTarget()
        {
            PutSwimmer(1, At(20f, 0f));
            RunUntil(FishState.Charge);
            var leg = shark.Entry;
            world.Swimmers.Clear();
            Run(2.5);
            Assert.IsTrue(shark.Entry.Equals(leg));
            RunUntil(FishState.Swim);
            Run(7.8);
            Assert.AreEqual("SwimAway", Doing);
            Run(0.5);
            Assert.AreEqual("Patrullar", shark.Branch.Name);
        }

        [Test]
        public void GivesUpFiveSecondsAfterLosingSight()
        {
            var swimmer = Ahead(shark, 24f, 0f);
            PutSwimmer(1, swimmer);
            Run(0.8);
            Assert.AreEqual("Approach", Doing);

            // Encerrado: no hay por dónde verlo.
            PutWall(swimmer, Vector3.one * 4f);
            Run(4.7);
            Assert.AreEqual("Approach", Doing);
            Run(0.5);
            Assert.AreEqual("Patrullar", shark.Branch.Name);
        }

        [Test]
        public void GivesUpAtFortyMeters()
        {
            PutSwimmer(1, Ahead(shark, 24f, 0f));
            Run(0.8);
            Assert.AreEqual("Approach", Doing);
            PutSwimmer(1, shark.Entry.PositionAt(world.Now) + Vector3.forward * 41f);
            Run(0.2);
            Assert.AreEqual("Patrullar", shark.Branch.Name);
        }

        // Patrulla

        [Test]
        public void PatrolsAroundTheSubmarineWithoutSwimmers()
        {
            world.Hull = Start + Vector3.right * 60f;
            Run(120);
            Assert.AreEqual("Patrullar", shark.Branch.Name);
            for (var i = 0; i < 6000; i++)
            {
                Step();
                Assert.LessOrEqual(Vector3.Distance(shark.Entry.PositionAt(world.Now), world.Hull), 36f);
                Assert.LessOrEqual(Vector3.Distance(shark.Entry.From, shark.Entry.To), 15.01f);
            }
        }

        // La segunda, junto al fondo de su capa, como todas las bases.
        [TestCase(-200f)]
        [TestCase(-496f)]
        public void PatrolsAroundADoorAndLeavesItWhenTheBaseIsEmpty(float height)
        {
            var door = new Vector3(0f, height, 60f);
            shark.Reset(CreateEntry(7, new Vector3(0f, height + 5f, 0f), world.Now), layer);
            world.Hull = new Vector3(0f, height, -60f);
            world.Doors.Add(door);
            Run(120);
            for (var i = 0; i < 6000; i++)
            {
                Step();
                Assert.AreEqual("Patrullar", shark.Branch.Name);
                Assert.AreEqual(Seat.Nobody, shark.Target);
                Assert.LessOrEqual(Vector3.Distance(shark.Entry.PositionAt(world.Now), door), 36f);
            }

            world.Doors.Clear();
            Run(180);
            Assert.LessOrEqual(Vector3.Distance(shark.Entry.PositionAt(world.Now), world.Hull), 36f);
        }

        [Test]
        public void ASwimmerCloserThanTheDoorAttractsMore()
        {
            var swimmer = Start + Vector3.right * 40f;
            world.Doors.Add(Start + Vector3.forward * 60f);
            PutSwimmer(1, swimmer);
            Assert.AreEqual(swimmer, world.FindNearestPrey(Start));
            PutSwimmer(1, Start + Vector3.right * 80f);
            Assert.AreEqual(world.Doors[0], world.FindNearestPrey(Start));
        }

        // Red

        [Test]
        public void ApproachSendsFewLegs()
        {
            var swimmer = Ahead(shark, 24f, 0f);
            PutSwimmer(1, swimmer);
            Run(0.7);
            Assert.AreEqual("Approach", Doing);
            var count = 0;
            var last = shark.Entry;
            for (var i = 0; i < 250; i++)
            {
                // Huye de lado, más despacio.
                PutSwimmer(1, swimmer + new Vector3(1.5f, 0f, 2f) * (i * (float)Frame));
                Step();
                count += shark.Entry.Equals(last) ? 0 : 1;
                last = shark.Entry;
            }

            Assert.LessOrEqual(count, 25);
        }

        // Reutilizar

        // Patrulla, ataca, descansa y vuelve a atacar, con el mismo azar los dos.
        [Test]
        public void ReusedBrainActsLikeANewOne()
        {
            var fresh = Record();

            // La vida anterior deja a medias una embestida contra una pared, su objetivo y la cuenta.
            shark.Dispose();
            brains.Clear();
            world.Swimmers.Clear();
            shark = CreateShark(9, Start + Vector3.down * 50f);
            PutSwimmer(3, Ahead(shark, 14f, 0f));
            RunUntil(FishState.Warning);
            PutWall(world.Swimmers[0].Position + Vector3.forward * 3f, new Vector3(20f, 20f, 1f));
            RunUntil(FishState.Charge);
            Run(0.5);
            Assert.AreEqual(3ul, shark.Target);
            walls.ForEach(Object.DestroyImmediate);
            walls.Clear();

            shark.Reset(CreateEntry(7, Start, 100d), layer);
            CollectionAssert.AreEqual(fresh, Record());
        }

        List<string> Record()
        {
            Random.InitState(5);
            var record = new List<string>();
            world.Now = 100d;
            world.Swimmers.Clear();
            for (var frame = 0; frame < 2000; frame++)
            {
                if (frame == 100)
                {
                    PutSwimmer(1, shark.Entry.PositionAt(world.Now) + (shark.Entry.To - shark.Entry.From).normalized * 20f);
                }

                shark.Decide();
                var leg = shark.Entry;
                record.Add($"{shark.Branch?.Name} {Doing} {leg.State} {leg.TargetId} {leg.Charge} {leg.StartTime:R} {leg.Duration:R} {leg.From:F5} {leg.To:F5}");
                world.Now += Frame;
            }

            Assert.IsTrue(record.Exists(line => line.StartsWith("Atacar Charge Charge 1 2")));
            return record;
        }

        [Test]
        public void AssetDoesNotChange()
        {
            var before = EditorJsonUtility.ToJson(species);
            PutSwimmer(1, At(20f, 0f));
            Run(40);
            Assert.AreEqual(before, EditorJsonUtility.ToJson(species));
            Assert.IsFalse(EditorUtility.IsDirty(species));
        }

        [Test]
        public void DecidingDoesNotAllocate()
        {
            PutSwimmer(1, At(20f, 0f));
            void Cycle()
            {
                shark.Reset(CreateEntry(7, Start, world.Now), layer);
                for (var i = 0; i < 2500; i++)
                {
                    shark.Decide();
                    world.Now += Frame;
                }
            }

            // La primera vez se compila.
            Cycle();
            Assert.That(Cycle, Is.Not.AllocatingGCMemory());
        }
    }
}
