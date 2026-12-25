using NUnit.Framework;
using Submarine.Player;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    public sealed class DiveRulesTests
    {
        VesselSettings settings;

        [SetUp]
        public void SetUp() => settings = ScriptableObject.CreateInstance<VesselSettings>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        [TestCase(0f, 0f, true)]
        [TestCase(0f, 3f, true)]
        [TestCase(0f, 3.1f, false)]
        [TestCase(0.01f, 0f, false)]
        public void DocksOnlyOnTheSurfaceAndWithinRange(float depth, float hatchToDock, bool expected)
        {
            Assert.AreEqual(expected, DiveRules.CanDock(depth, hatchToDock, settings));
        }

        [TestCase(true, 3f, true)]
        [TestCase(true, 3.1f, false)]
        [TestCase(false, 0f, false)]
        public void BoardsOnlyWhenDockedAndNearTheEdge(bool canDock, float playerToDockEdge, bool expected)
        {
            Assert.AreEqual(expected, DiveRules.CanBoard(canDock, playerToDockEdge, settings));
        }

        [TestCase(9.9f, false)]
        [TestCase(10f, true)]
        [TestCase(10.1f, true)]
        public void StartsAtTheStartDepth(float depth, bool expected)
        {
            Assert.AreEqual(expected, DiveRules.ShouldStart(false, depth, settings));
        }

        [TestCase(false, -1f, true)]
        [TestCase(false, 10f, true)]
        [TestCase(false, 10.1f, false)]
        [TestCase(true, 5f, false)]
        public void BringsAboardThoseOutsideAndNearTheSurface(bool isAboard, float playerDepth, bool expected)
        {
            Assert.AreEqual(expected, DiveRules.ShouldBringAboard(isAboard, playerDepth, settings));
        }

        [Test]
        public void SurfacingAwayFromTheDockKeepsTheSameDive()
        {
            var diveActive = DiveRules.ShouldStart(false, 10f, settings);
            Assert.IsTrue(diveActive);

            // Sube lejos del muelle y vuelve a bajar: ni termina ni empieza otra.
            Assert.IsFalse(DiveRules.ShouldEnd(diveActive, DiveRules.CanDock(0f, 3.1f, settings)));
            Assert.IsFalse(DiveRules.ShouldStart(diveActive, 10f, settings));

            Assert.IsTrue(DiveRules.ShouldEnd(diveActive, DiveRules.CanDock(0f, 3f, settings)));
        }

        [Test]
        public void DockingWithoutADiveEndsNothing()
        {
            Assert.IsFalse(DiveRules.ShouldEnd(false, true));
        }

        [TestCase(0, 0f, 3f, false, TestName = "Vacío junto al muelle: no reúne")]
        [TestCase(0, 0f, 3.1f, true, TestName = "Vacío y lejos: reúne")]
        [TestCase(0, 0.5f, 0f, true, TestName = "Vacío y sumergido junto al muelle: reúne")]
        [TestCase(1, 0f, 3.1f, false, TestName = "Con alguien a bordo y lejos: no reúne")]
        [TestCase(1, 50f, 0f, false, TestName = "Con alguien a bordo y sumergido: no reúne")]
        public void GathersTheCrewOnlyWhenNobodyCanBoard(int playersAboard, float depth, float hatchToDock, bool expected)
        {
            var canDock = DiveRules.CanDock(depth, hatchToDock, settings);
            Assert.AreEqual(expected, DiveRules.ShouldGatherCrew(playersAboard, canDock));
        }
    }
}
