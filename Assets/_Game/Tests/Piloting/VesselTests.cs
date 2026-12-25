using NUnit.Framework;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    public sealed class VesselTests
    {
        const float Tolerance = 0.001f;

        Vessel vessel;

        [SetUp]
        public void SetUp()
        {
            vessel = new GameObject().AddComponent<Vessel>();
            vessel.transform.SetPositionAndRotation(new Vector3(20f, -30f, 9f), Quaternion.Euler(0f, 90f, 0f));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(vessel.gameObject);

        [Test]
        public void DrawsTheCabinInsideTheTurnedHull()
        {
            // Con el casco girado 90°, el frente de la cabina mira a +X.
            var drawn = vessel.ToHull(new Vector3(0f, 999f, 4f));
            Assert.Less(Vector3.Distance(new Vector3(24f, -31f, 9f), drawn), Tolerance);
        }

        [Test]
        public void ConvertsFromTheCabinToTheHullAndBack()
        {
            vessel.transform.rotation = Quaternion.Euler(0f, 37f, 0f);
            var inCabin = new Vector3(1.5f, 999.15f, -3f);
            Assert.Less(Vector3.Distance(inCabin, vessel.ToCabin(vessel.ToHull(inCabin))), Tolerance);
        }

        [TestCase(0f, false)]
        [TestCase(-500f, false)]
        [TestCase(998.7f, true)]
        public void KnowsWhoIsInTheCabinByHeight(float height, bool expected)
        {
            Assert.AreEqual(expected, Vessel.IsInCabin(new Vector3(0f, height, 0f)));
        }

        // Avance y vertical en m/s, y la superficie, con su inclinación en grados: 0 es un suelo y 90, una pared a proa.
        [TestCase(13.89f, 0f, 90f, 13.89f, TestName = "De frente")]
        [TestCase(-5f, 0f, -90f, 5f, TestName = "Marcha atrás")]
        [TestCase(0f, -3f, 0f, 3f, TestName = "Contra el fondo")]
        [TestCase(0f, 3f, 180f, 3f, TestName = "Contra el techo")]
        [TestCase(13.89f, 0f, 0f, 0f, TestName = "Rozando el fondo")]
        [TestCase(-5f, 0f, 90f, 0f, TestName = "Alejándose")]
        [TestCase(4f, -3f, 30f, 4.598f, TestName = "Una ladera, avanzando y bajando")]
        public void OnlyTheSpeedAgainstTheSurfaceCounts(float forward, float vertical, float slope, float expected)
        {
            var normal = Quaternion.Euler(-slope, 0f, 0f) * Vector3.up;
            Assert.AreEqual(expected, Vessel.SpeedAgainst(new Vector3(0f, vertical, forward), normal), Tolerance);
        }

        [Test]
        public void ScrapingAWallAtTenDegreesIsASoftHit()
        {
            var velocity = Quaternion.Euler(0f, 80f, 0f) * Vector3.forward * (50f / VesselSettings.KmhPerMetersPerSecond);
            Assert.AreEqual(2.41f, Vessel.SpeedAgainst(velocity, Vector3.back), 0.01f);
        }
    }
}
