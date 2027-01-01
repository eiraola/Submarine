using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Submarine.Fauna;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;
using Random = UnityEngine.Random;

namespace Submarine.Piloting.Tests
{
    /// <summary>El casco contra los peces: cuándo se apartan, hacia dónde, y qué pasa si los toca.</summary>
    public sealed class FishHullTests
    {
        const double Frame = 0.02;

        // Sin uso en el juego: la barrera de aquí no se mezcla con la escena abierta.
        const int WallLayer = 31;
        const float FullSpeed = 70f / 3.6f;

        static readonly Vector3 HullSize = new Vector3(4f, 4f, 12f);
        static readonly Vector3 Hull = new Vector3(0f, -200f, 0f);

        readonly FaunaLayer layer = new FaunaLayer(97f, 82f, 93f, 10f, 500f, new Vector2[0], new SharkTier[0]);
        readonly List<FishBrain> brains = new List<FishBrain>();

        BoxCollider barrier;
        FaunaWorld world;
        Random.State random;

        [SetUp]
        public void SetUp()
        {
            random = Random.state;
            Random.InitState(3);
            barrier = new GameObject("Hull") { layer = WallLayer, hideFlags = HideFlags.HideAndDontSave }.AddComponent<BoxCollider>();
            barrier.size = HullSize;
            barrier.isTrigger = true;
            world = new FaunaWorld(new FishPaths(1 << WallLayer, 1 << WallLayer), brains) { Now = 100d, HullSize = HullSize };
            PutHull(Hull);
        }

        [TearDown]
        public void TearDown()
        {
            brains.ForEach(brain => brain.Dispose());
            brains.Clear();
            Object.DestroyImmediate(barrier.gameObject);
            Random.state = random;
        }

        void PutHull(Vector3 position)
        {
            world.Hull = position;
            barrier.transform.SetPositionAndRotation(position, world.HullRotation);
            Physics.SyncTransforms();
        }

        static FishBehavior Load(string name) => AssetDatabase.LoadAssetAtPath<FishBehavior>($"Assets/_Game/Settings/{name}Behavior.asset");

        FishBrain Create(FishBehavior species, Vector3 position)
        {
            var brain = new FishBrain(species, world);
            brain.Reset(new FishEntry { StartTime = world.Now, TargetId = Seat.Nobody, From = position, To = position, Id = 7 }, layer);
            brains.Add(brain);
            return brain;
        }

        // Un paso de todo: el casco avanza y el pez decide.
        void Step(FishBrain brain)
        {
            world.Now += Frame;
            PutHull(world.Hull + world.HullVelocity * (float)Frame);
            brain.Decide();
        }

        Vector3 PositionOf(FishBrain brain) => brain.Entry.PositionAt(world.Now);

        static void AssertNear(Vector3 expected, Vector3 actual) => Assert.Less(Vector3.Distance(expected, actual), 0.001f, actual.ToString("F4"));

        // Hacia dónde

        [TestCase(3f, 10f, 1f)]
        [TestCase(-3f, 10f, -1f)]
        [TestCase(3f, -10f, 1f)]
        [TestCase(-0.2f, 14f, -1f)]
        public void LeavesThePathByItsSide(float right, float ahead, float expected)
        {
            foreach (var heading in new[] { 0f, 70f, 200f })
            {
                var course = Quaternion.Euler(0f, heading, 0f);
                var direction = FaunaRules.DirectionOffPath(course * new Vector3(right, 0f, ahead), course * Vector3.forward * FullSpeed);
                AssertNear(course * Vector3.right * expected, direction);
            }
        }

        [Test]
        public void LeavesThePathAlsoFromDeadAhead()
        {
            foreach (var velocity in new[] { Vector3.forward * FullSpeed, Vector3.back * 5f, Vector3.down * 3f, Vector3.up * 3f })
            {
                var direction = FaunaRules.DirectionOffPath(velocity, velocity);
                Assert.AreEqual(1f, direction.magnitude, 0.001f);
                Assert.AreEqual(0f, Vector3.Dot(direction, velocity), 0.001f);
            }
        }

        [Test]
        public void LeavesAStillHullInAStraightLine()
        {
            var offset = new Vector3(3f, -1f, 10f);
            AssertNear(offset.normalized, FaunaRules.DirectionOffPath(offset, Vector3.zero));
            AssertNear(offset.normalized, FaunaRules.DirectionOffPath(offset, Vector3.forward * 0.3f));
            Assert.AreEqual(Vector3.zero, FaunaRules.DirectionOffPath(Vector3.zero, Vector3.zero));
        }

        // Atún

        // Metros del casco, no de su centro. El grupo llega algo menos de 3 m más allá de su centro.
        [TestCase(14f, "Apartarse del casco", FishState.Rush)]
        [TestCase(19f, "Pasear", FishState.Swim)]
        public void TunaLeavesWhenTheHullIsNear(float distance, string branch, FishState state)
        {
            var brain = Create(Load("Tuna"), Hull + Vector3.forward * (HullSize.z / 2f + distance));
            brain.Decide();
            Assert.AreEqual(branch, brain.Branch.Name);
            Assert.AreEqual(state, brain.Entry.State);
        }

        // El casco a 150 m por detrás y el nadador a 200 por delante.
        [Test]
        public void TunaPatrolsAroundTheHullWhenItIsNearerThanTheSwimmer()
        {
            var start = Hull + Vector3.forward * 150f;
            world.Swimmers.Add(new Swimmer(1, start + Vector3.forward * 200f));
            var brain = Create(Load("Tuna"), start);
            brain.Decide();
            Assert.AreEqual("Pasear", brain.Branch.Name);
            Assert.Less(brain.Entry.To.z, start.z);
        }

        [Test]
        public void PatrolPointsAreKeptOffTheHull()
        {
            world.HullRotation = Quaternion.Euler(0f, 70f, 0f);
            foreach (var offset in new[] { Vector3.zero, new Vector3(1f, 0f, 0f), new Vector3(0f, -10f, 3f), new Vector3(20f, 5f, -8f) })
            {
                var point = world.KeepOffHull(Hull + offset, 25f);
                Assert.AreEqual(25f, Vector3.Distance(point, world.ClosestHullPoint(point)), 0.001f, offset.ToString());
            }

            var far = Hull + Vector3.up * 40f;
            AssertNear(far, world.KeepOffHull(far, 25f));
            AssertNear(Hull, world.KeepOffHull(Hull, 0f));
        }

        [Test]
        public void HullGoesBeforeTheSwimmer()
        {
            var start = Hull + Vector3.forward * 40f;
            var brain = Create(Load("Tuna"), start);
            world.Swimmers.Add(new Swimmer(1, start + Vector3.right * 4f));
            brain.Decide();
            Assert.AreEqual("Huir", brain.Branch.Name);

            PutHull(start + Vector3.back * 15f);
            world.Now += 0.11;
            brain.Decide();
            Assert.AreEqual("Apartarse del casco", brain.Branch.Name);
        }

        [Test]
        public void TunaCalmsDownFarFromTheHull()
        {
            var tuna = Load("Tuna");
            var brain = Create(tuna, Hull + Vector3.right * 10f);
            brain.Decide();
            for (var time = 0d; time < 2.9; time += Frame)
            {
                Step(brain);
                Assert.AreEqual(FishState.Rush, brain.Entry.State);
            }

            for (var time = 0d; time < 0.4; time += Frame)
            {
                Step(brain);
            }

            Assert.AreEqual("Pasear", brain.Branch.Name);
            Assert.Greater(Vector3.Distance(PositionOf(brain), world.ClosestHullPoint(PositionOf(brain))), 20f);
        }

        // A 70 km/h por el centro del grupo o por un lado. Puede alcanzarlo, pero no lo deja dentro.
        [TestCase(0f)]
        [TestCase(2f)]
        [TestCase(-4f)]
        public void NoTunaStaysInsideAHullAtFullSpeed(float side)
        {
            var tuna = Load("Tuna");
            var brain = Create(tuna, Hull + new Vector3(side, 0f, 50f));
            world.HullVelocity = Vector3.forward * FullSpeed;
            for (var time = 0d; time < 6d; time += Frame)
            {
                Step(brain);
            }

            Assert.IsTrue(world.Paths.IsFree(PositionOf(brain), tuna.Radius));
            Assert.Greater(Mathf.Abs(PositionOf(brain).x), HullSize.x / 2f + tuna.Radius);
        }

        // Tiburón

        // Los mismos nodos en otra especie, sin tocar nada más.
        [Test]
        public void AnotherSpeciesCanUseTheNodes()
        {
            var species = Object.Instantiate(Load("Shark"));
            typeof(FishBehavior).GetField("branches", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(species, new[]
            {
                new FishBranch("Apartarse", true, new FishCondition[] { new HullNear() }, new FishAction[] { new FleeHull() })
            });
            var brain = Create(species, Hull + new Vector3(3f, 0f, 12f));
            Object.DestroyImmediate(species);
            world.HullVelocity = Vector3.forward * FullSpeed;
            brain.Decide();
            AssertNear(Vector3.right, (brain.Entry.To - brain.Entry.From).normalized);
        }

        [Test]
        public void KnowsWhenTheHullTouchesTheNose()
        {
            // El centro a 2 m del costado.
            var fish = Hull + Vector3.right * 4f;
            Assert.IsTrue(world.IsHullTouching(fish, Vector3.left, 2.5f));
            Assert.IsTrue(world.IsHullTouching(fish, Vector3.right, 2.5f), "la cola");
            Assert.IsFalse(world.IsHullTouching(fish, Vector3.left, 1.9f));
            Assert.IsFalse(world.IsHullTouching(fish, Vector3.forward, 2.5f));
            Assert.IsTrue(world.IsHullTouching(Hull, Vector3.forward, 2.5f), "dentro");
            Assert.IsFalse(world.IsHullTouching(Hull + Vector3.forward * 20f, Vector3.back, 2.5f));

            world.HullRotation = Quaternion.Euler(0f, 90f, 0f);
            Assert.IsTrue(world.IsHullTouching(fish, Vector3.forward, 2.5f));
        }

        FishBrain ChargeAt(Vector3 swimmer, Vector3 from)
        {
            var brain = Create(Load("Shark"), from);
            world.Swimmers.Add(new Swimmer(1, swimmer));
            for (var time = 0d; brain.Entry.State != FishState.Charge; time += Frame)
            {
                Assert.Less(time, 20d, "no embiste");
                Step(brain);
            }

            return brain;
        }

        [Test]
        public void HullInTheWayEndsTheChargeInARest()
        {
            PutHull(Hull + Vector3.right * 100f);
            var brain = ChargeAt(Hull + Vector3.forward * 20f, Hull);
            var leg = brain.Entry;

            // Le cae encima a mitad de camino.
            for (var time = 0d; time < 0.5; time += Frame)
            {
                Step(brain);
            }

            Assert.AreEqual(FishState.Charge, brain.Entry.State);
            PutHull(PositionOf(brain) + Vector3.up);
            Step(brain);
            Assert.AreEqual(FishState.Swim, brain.Entry.State);
            Assert.IsInstanceOf<SwimAway>(brain.Action);
            Assert.AreEqual(1, brain.Entry.Charge);
            Assert.Less(world.Now, leg.EndTime);

            for (var time = 0d; time < 6d; time += Frame)
            {
                Step(brain);
            }

            Assert.IsTrue(world.Paths.IsFree(PositionOf(brain), Load("Shark").Radius));
        }

        // Pegado al casco sigue siendo un blanco: si no, bastaría con arrimarse.
        [Test]
        public void ChargeAlongTheHullIsNotCut()
        {
            var side = HullSize.x / 2f + 0.5f;
            var swimmer = Hull + new Vector3(side, 0f, 0f);
            PutHull(Hull + Vector3.left * 100f);
            var brain = ChargeAt(swimmer, swimmer + Vector3.back * 20f);
            var leg = brain.Entry;
            var course = (leg.To - leg.From).normalized;

            // El casco, paralelo a la embestida y a medio metro.
            world.HullRotation = Quaternion.LookRotation(course);
            PutHull(leg.From + course * 14f + world.HullRotation * Vector3.left * side);
            while (world.Now < leg.EndTime - 2d * Frame)
            {
                Step(brain);
                Assert.AreEqual(FishState.Charge, brain.Entry.State);
            }
        }

        [Test]
        public void ChargeStopsBeforeAStillHull()
        {
            PutHull(Hull + Vector3.right * 100f);
            var brain = Create(Load("Shark"), Hull);
            var context = new FishContext(Load("Shark"), world);
            context.Reset(brain.Entry, layer);
            PutHull(Hull + Vector3.forward * 20f);
            context.SwimStraight(FishState.Charge, Vector3.forward, 24f, 9f, 0.3f);
            world.Now = context.Entry.EndTime;
            Assert.IsFalse(context.IsTouchedByHull());

            // Ni el dibujo lo mueve de donde ha acabado.
            var size = FaunaRules.HalfSizeOf(Vector3.forward, Load("Shark").Nose);
            Assert.AreEqual(Vector3.zero, Vessel.PushOut(context.Position - world.Hull, HullSize / 2f + size, 0f));
        }

        [Test]
        public void DrawnFishLeavesTheHullWithItsWholeBody()
        {
            foreach (var facing in new[] { Vector3.forward, Vector3.right, new Vector3(1f, 0.3f, -1f).normalized })
            {
                var size = FaunaRules.HalfSizeOf(facing, 2.48f);
                var fish = new Vector3(1.5f, 0.2f, 1f);
                fish += Vessel.PushOut(fish, HullSize / 2f + size, 1000f);
                Assert.IsFalse(world.IsHullTouching(Hull + fish, facing, 2.48f), facing.ToString());
            }
        }

        [Test]
        public void DecidingNearTheHullDoesNotAllocate()
        {
            var brain = Create(Load("Tuna"), Hull + Vector3.forward * 60f);
            void Cycle()
            {
                world.HullVelocity = Vector3.forward * FullSpeed;
                for (var time = 0d; time < 8d; time += Frame)
                {
                    Step(brain);
                }

                world.HullVelocity = Vector3.zero;
                PutHull(PositionOf(brain));
                for (var time = 0d; time < 5d; time += Frame)
                {
                    Step(brain);
                }

                PutHull(PositionOf(brain) + Vector3.back * 60f);
            }

            // La primera vez se compila.
            Cycle();
            Assert.That(Cycle, Is.Not.AllocatingGCMemory());
        }
    }
}
