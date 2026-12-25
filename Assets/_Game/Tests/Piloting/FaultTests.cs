using System.Collections.Generic;
using NUnit.Framework;
using Submarine.Player;

namespace Submarine.Piloting.Tests
{
    public sealed class FaultTests
    {
        [TestCase(1, FaultStep.Leak)]
        [TestCase(2, FaultStep.Dent)]
        [TestCase(3, FaultStep.Fire)]
        public void ANewFaultHasAsManyStepsAsItsLevel(int level, FaultStep first)
        {
            var fault = Fault.Create(level);
            Assert.IsTrue(fault.IsOpen);
            Assert.AreEqual(level, fault.Level);
            Assert.AreEqual(first, fault.Step);
            Assert.AreEqual(0f, fault.Progress);
            Assert.AreEqual(level, FaultStep.Leak - fault.Step + 1);
        }

        [TestCase(1, new[] { Tool.Welder })]
        [TestCase(2, new[] { Tool.Hammer, Tool.Welder })]
        [TestCase(3, new[] { Tool.Extinguisher, Tool.Hammer, Tool.Welder })]
        public void EveryStepNeedsItsToolInOrder(int level, Tool[] expected)
        {
            var tools = new List<Tool>();
            for (var fault = Fault.Create(level); fault.IsOpen; fault = fault.Advanced(1f))
            {
                Assert.AreEqual(level, fault.Level);
                Assert.AreEqual(0f, fault.Progress);
                tools.Add(Repairs.ToolFor(fault.Step));
            }

            CollectionAssert.AreEqual(expected, tools);
        }

        // Los cinco martillazos y los 100 pasos de física de 2 s, sin ninguno de más.
        [TestCase(5)]
        [TestCase(100)]
        public void AStepEndsWithItsLastShare(int shares)
        {
            var fault = Fault.Create(2);
            for (var i = 1; i < shares; i++)
            {
                fault = fault.Advanced(1f / shares);
                Assert.AreEqual(FaultStep.Dent, fault.Step);
                Assert.AreEqual((float)i / shares, fault.Progress, 0.0001f);
            }

            Assert.IsTrue(fault.Advanced(1f / shares).Equals(new Fault { Level = 2, Step = FaultStep.Leak }));
        }

        [Test]
        public void TheDefaultValueIsAFreeSite() => Assert.IsFalse(default(Fault).IsOpen);

        [Test]
        public void EqualsComparesEveryField()
        {
            var fault = new Fault { Level = 2, Step = FaultStep.Dent, Progress = 0.4f };
            Assert.IsTrue(fault.Equals(new Fault { Level = 2, Step = FaultStep.Dent, Progress = 0.4f }));
            Assert.IsFalse(fault.Equals(new Fault { Level = 3, Step = FaultStep.Dent, Progress = 0.4f }));
            Assert.IsFalse(fault.Equals(new Fault { Level = 2, Step = FaultStep.Leak, Progress = 0.4f }));
            Assert.IsFalse(fault.Equals(new Fault { Level = 2, Step = FaultStep.Dent, Progress = 0.6f }));
        }
    }
}
