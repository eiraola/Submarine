using NUnit.Framework;
using Submarine.Player;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    public sealed class ReturnBeaconTests
    {
        static readonly Vector3 HullSize = new Vector3(4f, 4f, 12f);
        const float BeaconSize = 2f;

        [TestCase(0f, 0f, 0f, true)]
        [TestCase(4f, 0f, 0f, true)]
        [TestCase(-4.01f, 0f, 0f, false)]
        [TestCase(0f, 4f, 0f, true)]
        [TestCase(0f, 4.01f, 0f, false)]
        [TestCase(0f, 0f, -8f, true)]
        [TestCase(0f, 0f, 8.01f, false)]
        public void IsHiddenWithinTheHullPlusItsSize(float x, float y, float z, bool expected)
        {
            Assert.AreEqual(expected, ReturnBeacon.IsNearHull(new Vector3(x, y, z), HullSize, BeaconSize));
        }
    }
}
