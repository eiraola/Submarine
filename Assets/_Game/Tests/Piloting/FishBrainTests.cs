using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Submarine.Fauna;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Submarine.Piloting.Tests
{
    public sealed class FishBrainTests
    {
        const string TunaPath = "Assets/_Game/Settings/TunaBehavior.asset";
        const double Frame = 0.02;

        static readonly Vector3 Start = new Vector3(0f, -50f, 0f);
        static readonly Vector3 FarHull = new Vector3(0f, -50f, 1000f);
        static readonly Vector3 HullSize = new Vector3(4f, 4f, 12f);

        readonly FaunaLayer layer = new FaunaLayer(0f, 97f, 82f, 93f, 10f, 500f, new Vector2[0], new SharkTier[0]);

        readonly List<Object> created = new List<Object>();
        readonly List<FishBrain> brains = new List<FishBrain>();

        FaunaWorld world;

        // Nodos nuevos, escritos fuera del motor y sin registrarlos en ningún sitio.

        /// <summary>Se cumple mientras haya alguien en el agua.</summary>
        [Serializable]
        sealed class AnySwimmer : FishCondition
        {
            public override bool IsMet(FishContext fish) => fish.World.Swimmers.Count > 0;
        }

        /// <summary>Termina como se le pide tras unas cuantas decisiones.</summary>
        [Serializable]
        sealed class Wait : FishAction
        {
            [SerializeField] int decisions;
            [SerializeField] FishStatus result;

            // Serializado a propósito: si el asset se compartiera, se vería.
            [SerializeField] int count;

            public Wait(int decisions, FishStatus result)
            {
                this.decisions = decisions;
                this.result = result;
            }

            public int Count => count;

            public override void Begin(FishContext fish) => count = 0;

            public override FishStatus Tick(FishContext fish) => ++count < decisions ? FishStatus.Running : result;
        }

        /// <summary>Se cumple tras tres decisiones, como quien tarda en ver a alguien.</summary>
        [Serializable]
        sealed class SeenForAWhile : FishCondition
        {
            int count;

            public override void Reset() => count = 0;

            public override bool IsMet(FishContext fish) => ++count >= 3;
        }

        [Serializable]
        sealed class SwimDown : FishAction
        {
            [SerializeField] float speed = 2f;

            public override void Begin(FishContext fish) => fish.Swim(FishState.Swim, Vector3.down, 10f, speed);

            public override FishStatus Tick(FishContext fish) => fish.LegEnded ? FishStatus.Done : FishStatus.Running;
        }

        /// <summary>Se cumple siempre y anota un objetivo y una amenaza.</summary>
        [Serializable]
        sealed class MarksSwimmer : FishCondition
        {
            public override bool IsMet(FishContext fish)
            {
                fish.Target = 1;
                fish.Threat = 1;
                return true;
            }
        }

        /// <summary>Se cumple con alguien en el agua y lo anota como amenaza.</summary>
        [Serializable]
        sealed class Threatened : FishCondition
        {
            public override bool IsMet(FishContext fish)
            {
                if (fish.World.Swimmers.Count == 0)
                {
                    return false;
                }

                fish.Threat = fish.World.Swimmers[0].Id;
                return true;
            }
        }

        /// <summary>Apunta lo que encuentra al empezar.</summary>
        [Serializable]
        sealed class Recall : FishAction
        {
            public ulong Target { get; private set; }
            public ulong Threat { get; private set; }

            public override void Begin(FishContext fish)
            {
                Target = fish.Target;
                Threat = fish.Threat;
            }

            public override FishStatus Tick(FishContext fish) => FishStatus.Running;
        }

        [SetUp]
        public void SetUp()
        {
            // Sin capas: agua libre, haya la escena que haya abierta.
            world = new FaunaWorld(new FishPaths(default, default), brains) { Now = 100d, Hull = FarHull, HullSize = HullSize };
        }

        [TearDown]
        public void TearDown()
        {
            brains.ForEach(brain => brain.Dispose());
            created.ForEach(Object.DestroyImmediate);
            brains.Clear();
            created.Clear();
        }

        static FishBehavior LoadTuna() => AssetDatabase.LoadAssetAtPath<FishBehavior>(TunaPath);

        FishBehavior CreateSpecies(params FishBranch[] branches)
        {
            var species = ScriptableObject.CreateInstance<FishBehavior>();
            typeof(FishBehavior).GetField("branches", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(species, branches);
            created.Add(species);
            return species;
        }

        static FishBranch CreateBranch(string name, bool isInterruptible, FishCondition condition, params FishAction[] actions)
        {
            return new FishBranch(name, isInterruptible, condition == null ? new FishCondition[0] : new[] { condition }, actions);
        }

        FishBrain CreateBrain(FishBehavior species, Vector3 position)
        {
            var entry = new FishEntry { StartTime = world.Now, TargetId = Seat.Nobody, From = position, To = position, Id = 7 };
            var brain = new FishBrain(species, world);
            brain.Reset(entry, layer);
            brains.Add(brain);
            return brain;
        }

        void Run(FishBrain brain, double seconds)
        {
            for (var end = world.Now + seconds; world.Now < end; world.Now += Frame)
            {
                brain.Decide();
            }
        }

        void DecideNext(FishBrain brain)
        {
            world.Now += 0.11;
            brain.Decide();
        }

        void PutSwimmer(Vector3 position)
        {
            world.Swimmers.Clear();
            world.Swimmers.Add(new Swimmer(1, position));
        }

        // Motor

        [Test]
        public void FirstBranchThatCanStartWins()
        {
            var species = CreateSpecies(
                CreateBranch("Arriba", true, new AnySwimmer(), new Wait(99, FishStatus.Done)),
                CreateBranch("Medio", true, null, new Wait(99, FishStatus.Done)),
                CreateBranch("Abajo", true, null, new Wait(99, FishStatus.Done)));

            var alone = CreateBrain(species, Start);
            alone.Decide();
            Assert.AreEqual("Medio", alone.Branch.Name);

            PutSwimmer(Start);
            var watched = CreateBrain(species, Start);
            watched.Decide();
            Assert.AreEqual("Arriba", watched.Branch.Name);
        }

        [TestCase(true, "Arriba")]
        [TestCase(false, "Abajo")]
        public void OnlyInterruptibleBranchesAreCut(bool isInterruptible, string expected)
        {
            var brain = CreateBrain(CreateSpecies(
                CreateBranch("Arriba", true, new AnySwimmer(), new Wait(99, FishStatus.Done)),
                CreateBranch("Abajo", isInterruptible, null, new Wait(4, FishStatus.Done))), Start);
            brain.Decide();
            PutSwimmer(Start);
            DecideNext(brain);
            Assert.AreEqual(expected, brain.Branch.Name);

            // La que no se corta deja paso al terminar.
            for (var i = 0; i < 4; i++)
            {
                DecideNext(brain);
            }

            Assert.AreEqual("Arriba", brain.Branch.Name);
        }

        [TestCase(false, Seat.Nobody)]
        [TestCase(true, 1ul)]
        public void CuttingABranchForgetsWhatTheNewOneDidNotSet(bool setsThreat, ulong threat)
        {
            var condition = setsThreat ? (FishCondition)new Threatened() : new AnySwimmer();
            var brain = CreateBrain(CreateSpecies(
                CreateBranch("Arriba", true, condition, new Recall()),
                CreateBranch("Abajo", true, new MarksSwimmer(), new Wait(99, FishStatus.Done))), Start);
            brain.Decide();

            // Sin nada que la corte, conserva lo suyo.
            DecideNext(brain);
            Assert.AreEqual(1ul, brain.Target);

            PutSwimmer(Start);
            DecideNext(brain);
            var recall = (Recall)brain.Action;
            Assert.AreEqual(Seat.Nobody, recall.Target);
            Assert.AreEqual(threat, recall.Threat);
        }

        [Test]
        public void LowerBranchesDoNotCut()
        {
            var brain = CreateBrain(CreateSpecies(
                CreateBranch("Arriba", true, new AnySwimmer(), new Wait(99, FishStatus.Done)),
                CreateBranch("Abajo", true, null, new Wait(99, FishStatus.Done))), Start);
            PutSwimmer(Start);
            brain.Decide();

            // Sigue aunque su condición ya no se cumpla: solo cuenta para empezar.
            world.Swimmers.Clear();
            DecideNext(brain);
            Assert.AreEqual("Arriba", brain.Branch.Name);
        }

        [Test]
        public void DoneGoesToTheNextActionInTheSameDecision()
        {
            var brain = CreateBrain(CreateSpecies(
                CreateBranch("Una", true, null, new Wait(2, FishStatus.Done), new SwimDown())), Start);
            brain.Decide();
            Assert.IsInstanceOf<Wait>(brain.Action);
            DecideNext(brain);
            Assert.IsInstanceOf<SwimDown>(brain.Action);
            Assert.AreEqual(world.Now, brain.Entry.StartTime);
        }

        [Test]
        public void FailedSkipsTheRestAndChoosesAgain()
        {
            var brain = CreateBrain(CreateSpecies(
                CreateBranch("Una", true, null, new Wait(2, FishStatus.Failed), new SwimDown())), Start);
            brain.Decide();
            DecideNext(brain);
            Assert.IsNull(brain.Branch);
            Assert.IsNull(brain.Action);
            Assert.AreEqual(0f, brain.Entry.Duration);

            DecideNext(brain);
            Assert.IsInstanceOf<Wait>(brain.Action);
        }

        [Test]
        public void NewNodeSwimsWithoutTouchingTheEngine()
        {
            var brain = CreateBrain(CreateSpecies(CreateBranch("Bajar", true, null, new SwimDown())), Start);
            Assert.IsTrue(brain.Decide());
            Assert.IsFalse(brain.Decide());
            Assert.Less(Vector3.Distance(Start + Vector3.down * 10f, brain.Entry.To), 0.001f);
            Assert.AreEqual(5f, brain.Entry.Duration, 0.001f);
        }

        // Copias

        [Test]
        public void FishOfTheSameSpeciesDoNotShareState()
        {
            var species = CreateSpecies(CreateBranch("Una", true, null, new Wait(99, FishStatus.Done)));
            var before = EditorJsonUtility.ToJson(species);
            var first = CreateBrain(species, Start);
            var second = CreateBrain(species, Start);
            first.Decide();
            DecideNext(first);
            DecideNext(first);
            second.Decide();

            Assert.AreNotSame(first.Action, second.Action);
            Assert.AreEqual(3, ((Wait)first.Action).Count);
            Assert.AreEqual(1, ((Wait)second.Action).Count);
            Assert.AreEqual(0, ((Wait)species.Branches[0].Actions[0]).Count);
            Assert.AreEqual(before, EditorJsonUtility.ToJson(species));
        }

        [Test]
        public void TunaAssetDoesNotChange()
        {
            var tuna = LoadTuna();
            var before = EditorJsonUtility.ToJson(tuna);
            PutSwimmer(Start);
            var brain = CreateBrain(tuna, Start);
            Run(brain, 6);
            for (var i = 0; i < tuna.Branches.Count; i++)
            {
                CollectionAssert.DoesNotContain(tuna.Branches[i].Actions, brain.Action);
            }

            Assert.AreEqual(before, EditorJsonUtility.ToJson(tuna));
            Assert.IsFalse(EditorUtility.IsDirty(tuna));
        }

        // Reutilizar

        [Test]
        public void ReusedBrainForgetsTheConditionsTime()
        {
            var brain = CreateBrain(CreateSpecies(
                CreateBranch("Visto", false, new SeenForAWhile(), new Wait(99, FishStatus.Done)),
                CreateBranch("Pasear", true, null, new Roam())), Start);
            for (var fish = 0; fish < 2; fish++)
            {
                brain.Reset(brain.Entry, layer);
                Assert.IsNull(brain.Branch);
                brain.Decide();
                DecideNext(brain);
                Assert.AreEqual("Pasear", brain.Branch.Name);
                DecideNext(brain);
                Assert.AreEqual("Visto", brain.Branch.Name);
            }
        }

        // Pasea, huye y vuelve a pasear, con el mismo azar los dos.
        [Test]
        public void ReusedBrainActsLikeANewOne()
        {
            var fresh = Record(CreateBrain(LoadTuna(), Start));

            var reused = CreateBrain(LoadTuna(), Start + Vector3.down * 100f);
            PutSwimmer(Start + Vector3.down * 98f);
            Run(reused, 1);
            Assert.AreEqual("Huir", reused.Branch.Name);
            world.Now = 100d;
            reused.Reset(new FishEntry { StartTime = 100d, TargetId = Seat.Nobody, From = Start, To = Start, Id = 7 }, layer);
            CollectionAssert.AreEqual(fresh, Record(reused));
        }

        List<string> Record(FishBrain brain)
        {
            var random = Random.state;
            Random.InitState(5);
            var record = new List<string>();
            world.Now = 100d;
            world.Swimmers.Clear();
            for (var frame = 0; frame < 600; frame++)
            {
                if (frame == 200)
                {
                    PutSwimmer(brain.Entry.PositionAt(world.Now));
                }

                brain.Decide();
                var leg = brain.Entry;
                record.Add($"{brain.Branch?.Name} {leg.State} {leg.StartTime:R} {leg.Duration:R} {leg.From:F5} {leg.To:F5}");
                world.Now += Frame;
            }

            Random.state = random;
            Assert.IsTrue(record.Exists(line => line.StartsWith("Huir")));
            StringAssert.StartsWith("Pasear", record[record.Count - 1]);
            return record;
        }

        // Assets

        [Test]
        public void EverySpeciesIsComplete()
        {
            var guids = AssetDatabase.FindAssets("t:" + nameof(FishBehavior));
            Assert.IsNotEmpty(guids);
            foreach (var guid in guids)
            {
                var species = AssetDatabase.LoadAssetAtPath<FishBehavior>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotEmpty(species.Branches, species.name);
                Assert.IsFalse(SerializationUtility.HasManagedReferencesWithMissingTypes(species), species.name);
                foreach (var branch in species.Branches)
                {
                    var where = $"{species.name}, {branch.Name}";
                    CollectionAssert.AllItemsAreNotNull(branch.Conditions, where);
                    CollectionAssert.AllItemsAreNotNull(branch.Actions, where);
                    Assert.IsNotEmpty(branch.Actions, where);
                }

                Assert.IsEmpty(species.Branches[species.Branches.Count - 1].Conditions, species.name);
            }
        }

        // Lo que hace el Inspector al pulsar «+» con algo ya en la lista.
        [Test]
        public void RepeatedNodesAreSeparated()
        {
            var species = Object.Instantiate(LoadTuna());
            created.Add(species);
            var data = new SerializedObject(species);
            var branches = data.FindProperty("branches");
            branches.GetArrayElementAtIndex(0).FindPropertyRelative("actions").arraySize++;
            branches.arraySize++;
            data.ApplyModifiedPropertiesWithoutUndo();

            var seen = new HashSet<object>();
            foreach (var branch in species.Branches)
            {
                foreach (var action in branch.Actions)
                {
                    Assert.IsTrue(action == null || seen.Add(action), branch.Name);
                }
            }
        }

        // Atún

        // A esta distancia del atún más cercano, por fuera del grupo.
        static Vector3 PointAt(FishBrain brain, float distance, double now)
        {
            var offset = FaunaRules.FormationOffset(brain.Entry.Id, 0, now, LoadTuna());
            return brain.Entry.PositionAt(now) + offset + offset.normalized * distance;
        }

        [TestCase(7f, "Pasear", FishState.Swim)]
        [TestCase(5f, "Huir", FishState.Rush)]
        public void TunaFleesOnlyWhenNear(float distance, string branch, FishState state)
        {
            var brain = CreateBrain(LoadTuna(), Start);
            brain.Decide();
            Assert.AreEqual("Pasear", brain.Branch.Name);

            world.Now += 0.11;
            PutSwimmer(PointAt(brain, distance, world.Now));
            brain.Decide();
            Assert.AreEqual(branch, brain.Branch.Name);
            Assert.AreEqual(state, brain.Entry.State);
        }

        [Test]
        public void TunaCalmsDownAfterThreeSeconds()
        {
            PutSwimmer(Start + Vector3.right * 5f);
            var brain = CreateBrain(LoadTuna(), Start);
            Run(brain, 2.9);
            Assert.AreEqual(FishState.Rush, brain.Entry.State);
            Assert.AreEqual(8f, Vector3.Distance(brain.Entry.From, brain.Entry.To) / brain.Entry.Duration, 0.01f);
            Assert.Greater(Vector3.Distance(world.Swimmers[0].Position, brain.Entry.PositionAt(world.Now)), 20f);

            Run(brain, 0.4);
            Assert.AreEqual(FishState.Swim, brain.Entry.State);
            Assert.AreEqual("Pasear", brain.Branch.Name);
        }

        [Test]
        public void TunaKeepsFleeingWhileFollowed()
        {
            PutSwimmer(Start + Vector3.right * 5f);
            var brain = CreateBrain(LoadTuna(), Start);
            for (var end = world.Now + 6d; world.Now < end; world.Now += Frame)
            {
                brain.Decide();
                PutSwimmer(PointAt(brain, 11f, world.Now));
            }

            Assert.AreEqual(FishState.Rush, brain.Entry.State);

            PutSwimmer(PointAt(brain, 13f, world.Now));
            Run(brain, 0.3);
            Assert.AreEqual(FishState.Swim, brain.Entry.State);
        }

        [Test]
        public void TunaFinishesFleeingWhenTheSwimmerIsGone()
        {
            PutSwimmer(Start + Vector3.right * 5f);
            var brain = CreateBrain(LoadTuna(), Start);
            Run(brain, 0.5);
            world.Swimmers.Clear();
            Run(brain, 2.3);
            Assert.AreEqual(FishState.Rush, brain.Entry.State);
            Run(brain, 0.5);
            Assert.AreEqual(FishState.Swim, brain.Entry.State);
        }

        [Test]
        public void TunaStaysBelowItsMinimumDepth()
        {
            var tuna = LoadTuna();
            var brain = CreateBrain(tuna, new Vector3(0f, -14f, 0f));
            for (var end = world.Now + 20d; world.Now < end; world.Now += Frame)
            {
                PutSwimmer(brain.Entry.PositionAt(world.Now) + new Vector3(1f, -4f, 0f));
                brain.Decide();
                Assert.LessOrEqual(brain.Entry.To.y, -10f - tuna.Radius + 0.001f);
            }
        }

        // Paseando, huyendo y al cambiar de uno a otro.
        [Test]
        public void DecidingDoesNotAllocate()
        {
            var brain = CreateBrain(LoadTuna(), Start);
            void Cycle()
            {
                world.Swimmers.Clear();
                Run(brain, 10);
                world.Swimmers.Add(new Swimmer(1, brain.Entry.PositionAt(world.Now)));
                Run(brain, 5);
            }

            // La primera vez se compila y crece la lista.
            Cycle();
            Assert.That(Cycle, Is.Not.AllocatingGCMemory());
        }
    }
}
