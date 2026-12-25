using NUnit.Framework;
using UnityEditor;

namespace Submarine.Piloting.Tests
{
    /// <summary>Con los datos reales del submarino.</summary>
    public sealed class EnergyTests
    {
        const int MovementDemand = 8;
        const int MaxEnergy = 15;

        static readonly int[][] InvalidUnits =
        {
            null,
            new int[0],
            new[] { 6, 6 },
            new[] { 6, 6, 3, 0 },
            new[] { -1, 6, 3 },
            new[] { 9, 0, 0 },
            new[] { 0, 9, 0 },
            new[] { 0, 0, 5 },
            new[] { 8, 8, 0 }
        };

        VesselSettings settings;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            settings = AssetDatabase.LoadAssetAtPath<VesselSettings>("Assets/_Game/Settings/VesselSettings.asset");
        }

        [Test]
        public void TheAssetHasTheAgreedSystems()
        {
            Assert.AreEqual(MaxEnergy, settings.MaxEnergy);
            Assert.AreEqual(3, settings.EnergySystems.Count);
            AssertSystem(EnergySystem.Movement, "Movimiento", 6, 8, 10);
            AssertSystem(EnergySystem.Radar, "Radar", 6, 8);
            AssertSystem(EnergySystem.Shields, "Escudos", 3, 4);
            Assert.AreEqual(settings.SpeedLevels.Count, settings.EnergySystems[(int)EnergySystem.Movement].Demands.Count);
        }

        [Test]
        public void EnergyCoversThreeQuartersOfTheStartingDemand()
        {
            var demand = 0;
            for (var i = 0; i < settings.EnergySystems.Count; i++)
            {
                demand += settings.DemandOf((EnergySystem)i, 1);
            }

            Assert.AreEqual(0.75f, (float)settings.MaxEnergy / demand);
        }

        [Test]
        public void OnlyMovementDemandGrowsWithTheSpeedLevel()
        {
            Assert.AreEqual(8, settings.DemandOf(EnergySystem.Movement, 1));
            Assert.AreEqual(10, settings.DemandOf(EnergySystem.Movement, 2));
            Assert.AreEqual(8, settings.DemandOf(EnergySystem.Radar, 2));
            Assert.AreEqual(4, settings.DemandOf(EnergySystem.Shields, 2));
        }

        [Test]
        public void ANewGameStartsWithEverythingAssigned()
        {
            var energy = settings.CreateStartEnergy();
            CollectionAssert.AreEqual(new[] { 6, 6, 3 }, energy.ToArray());
            Assert.AreEqual(settings.MaxEnergy, energy.Total);
        }

        [TestCase(true, 5)]
        [TestCase(false, 3)]
        public void ChangeMovesOneUnit(bool isAdding, int expected)
        {
            var energy = Create(4, 6, 3);
            Assert.AreEqual(EnergyResult.Done, energy.Change(EnergySystem.Movement, isAdding, MovementDemand, MaxEnergy));
            CollectionAssert.AreEqual(new[] { expected, 6, 3 }, energy.ToArray());
        }

        // En el tercero se cumplen los dos motivos: manda el tope.
        [TestCase(8, 0, 0, true, EnergyResult.AtMaximum)]
        [TestCase(6, 6, 3, true, EnergyResult.NoFreeEnergy)]
        [TestCase(8, 7, 0, true, EnergyResult.AtMaximum)]
        [TestCase(0, 6, 3, false, EnergyResult.AtZero)]
        public void ARejectedChangeLeavesEverythingTheSame(int movement, int radar, int shields, bool isAdding, EnergyResult expected)
        {
            var energy = Create(movement, radar, shields);
            Assert.AreEqual(expected, energy.Change(EnergySystem.Movement, isAdding, MovementDemand, MaxEnergy));
            CollectionAssert.AreEqual(new[] { movement, radar, shields }, energy.ToArray());
        }

        [Test]
        public void AddingStopsAtTheAvailableEnergy()
        {
            const int available = 9;
            var energy = Create(4, 3, 1);
            Assert.AreEqual(EnergyResult.Done, energy.Change(EnergySystem.Movement, true, MovementDemand, available));
            Assert.AreEqual(EnergyResult.NoFreeEnergy, energy.Change(EnergySystem.Movement, true, MovementDemand, available));
            CollectionAssert.AreEqual(new[] { 5, 3, 1 }, energy.ToArray());
        }

        [TestCase(new[] { 1, 4, 6, 9 }, 13, new[] { 0, 2, 4, 7 }, TestName = "Trim: el ejemplo del GDD")]
        [TestCase(new[] { 6, 6, 3 }, 13, new[] { 5, 5, 3 }, TestName = "Trim: nivel 1")]
        [TestCase(new[] { 6, 6, 3 }, 11, new[] { 4, 5, 2 }, TestName = "Trim: nivel 2")]
        [TestCase(new[] { 6, 6, 3 }, 9, new[] { 4, 4, 1 }, TestName = "Trim: nivel 3")]
        [TestCase(new[] { 6, 6, 3 }, 3, new[] { 1, 2, 0 }, TestName = "Trim: el mínimo")]
        [TestCase(new[] { 10, 2, 2 }, 12, new[] { 9, 1, 2 }, TestName = "Trim: reparto disparejo")]
        [TestCase(new[] { 6, 3, 0 }, 9, new[] { 6, 3, 0 }, TestName = "Trim: justo lo disponible")]
        [TestCase(new[] { 4, 2, 1 }, 9, new[] { 4, 2, 1 }, TestName = "Trim: con energía libre")]
        [TestCase(new[] { 0, 0, 0 }, 3, new[] { 0, 0, 0 }, TestName = "Trim: todo a cero")]
        [TestCase(new[] { 0, 8, 0 }, 3, new[] { 0, 3, 0 }, TestName = "Trim: un solo sistema")]
        public void TrimTakesEvenlyFromTheSystemsWithEnergy(int[] units, int available, int[] expected)
        {
            var energy = Create(units);
            energy.Trim(available);
            CollectionAssert.AreEqual(expected, energy.ToArray());
        }

        [TestCase(1)]
        [TestCase(2)]
        public void ALongSequenceNeverLeavesTheLimits(int level)
        {
            const int changes = 2000;
            var random = new System.Random(7);
            var energy = settings.CreateStartEnergy();
            for (var i = 0; i < changes; i++)
            {
                var system = (EnergySystem)random.Next(settings.EnergySystems.Count);
                var isAdding = random.Next(3) > 0;
                energy.Change(system, isAdding, settings.DemandOf(system, level), settings.MaxEnergy);
                Assert.IsTrue(settings.IsEnergyValid(energy.ToArray(), level));
            }
        }

        [Test]
        public void EqualsComparesEverySystem()
        {
            var energy = Create(6, 5, 3);
            Assert.IsTrue(energy.Equals(Create(6, 5, 3)));
            Assert.IsFalse(energy.Equals(Create(5, 5, 3)));
            Assert.IsFalse(energy.Equals(Create(6, 6, 3)));
            Assert.IsFalse(energy.Equals(Create(6, 5, 2)));
            Assert.IsFalse(Create(0, 0, 0).Equals(default));
        }

        [Test]
        public void TheDefaultValueIsZeroForEverySystem()
        {
            var energy = default(EnergyAllocation);
            Assert.AreEqual(0, energy.Total);
            Assert.AreEqual(0, energy.UnitsOf(EnergySystem.Movement));
            Assert.AreEqual(0, energy.UnitsOf(EnergySystem.Shields));
        }

        [TestCaseSource(nameof(InvalidUnits))]
        public void RejectsInvalidUnits(int[] units) => Assert.IsFalse(settings.IsEnergyValid(units, 1));

        [Test]
        public void AcceptsAllZeroAndTheStartInBothLevels()
        {
            foreach (var level in new[] { 1, 2 })
            {
                Assert.IsTrue(settings.IsEnergyValid(new[] { 0, 0, 0 }, level));
                Assert.IsTrue(settings.IsEnergyValid(new[] { 6, 6, 3 }, level));
            }
        }

        [Test]
        public void TenUnitsInMovementNeedLevelTwo()
        {
            var units = new[] { 10, 5, 0 };
            Assert.IsFalse(settings.IsEnergyValid(units, 1));
            Assert.IsTrue(settings.IsEnergyValid(units, 2));
        }

        void AssertSystem(EnergySystem system, string name, int start, params int[] demands)
        {
            var data = settings.EnergySystems[(int)system];
            Assert.AreEqual(name, data.Name);
            Assert.AreEqual(start, data.Start);
            CollectionAssert.AreEqual(demands, data.Demands);
        }

        static EnergyAllocation Create(params int[] units) => new EnergyAllocation(units);
    }
}
