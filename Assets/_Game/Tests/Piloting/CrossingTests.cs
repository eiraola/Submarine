using NUnit.Framework;
using Submarine.Player;
using Submarine.UI;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    /// <summary>El cruce de una fosa a otra.</summary>
    public sealed class CrossingTests
    {
        const float MinTime = 0.5f;
        const float MaxTime = 10f;

        [TestCase(0.49f, 0, false)]
        [TestCase(0.5f, 0, true)]
        [TestCase(9.9f, 1, false)]
        [TestCase(10f, 1, true)]
        public void EndsWhenEveryoneHasLoadedOrTimeIsUp(float elapsed, int stillLoading, bool expected)
        {
            Assert.AreEqual(expected, DiveRules.ShouldEndCrossing(elapsed, stillLoading, MinTime, MaxTime));
        }

        [TestCase(0f, CrossingPhase.Leaving, 0.1f)]
        [TestCase(0.95f, CrossingPhase.Leaving, 1f)]
        [TestCase(0.2f, CrossingPhase.Arriving, 1f)]
        [TestCase(1f, CrossingPhase.None, 0.9f)]
        [TestCase(0.05f, CrossingPhase.None, 0f)]
        public void TheImageIsFullyCoveredOnceInTheOtherTrench(float shade, CrossingPhase phase, float expected)
        {
            Assert.AreEqual(expected, ExpeditionHud.CrossingShade(shade, phase, 0.1f), 0.0001f);
        }

        [Test]
        public void OnlyTheBodiesNobodyCarriesOutsideAreLeftBehind()
        {
            var inWater = new BodyEntry { CarrierId = Seat.Nobody, Position = new Vector3(10f, -400f, 0f) };
            var carried = inWater;
            carried.CarrierId = 2;
            var aboard = inWater;
            aboard.Position = Vessel.CabinOrigin;
            Assert.IsTrue(inWater.IsOutside);
            Assert.IsFalse(carried.IsOutside);
            Assert.IsFalse(aboard.IsOutside);
        }

        // Netcode no envía un cambio que Equals no vea.
        [Test]
        public void EqualsSeesEveryField()
        {
            var crossing = new Crossing { Number = 1, Phase = CrossingPhase.Leaving };
            Assert.IsTrue(crossing.Equals(crossing));
            Assert.IsFalse(crossing.Equals(new Crossing { Number = 2, Phase = CrossingPhase.Leaving }));
            Assert.IsFalse(crossing.Equals(new Crossing { Number = 1, Phase = CrossingPhase.Arriving }));
            Assert.IsFalse(crossing.Equals(new Crossing { Number = 1, Phase = CrossingPhase.Leaving, IsPortal = true }));
        }
    }
}
