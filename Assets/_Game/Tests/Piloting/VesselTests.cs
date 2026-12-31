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
            var drawn = vessel.ToHull(Vessel.CabinOrigin + new Vector3(0f, -1f, 4f));
            Assert.Less(Vector3.Distance(new Vector3(24f, -31f, 9f), drawn), Tolerance);
        }

        [Test]
        public void ConvertsFromTheCabinToTheHullAndBack()
        {
            vessel.transform.rotation = Quaternion.Euler(0f, 37f, 0f);
            var inCabin = Vessel.CabinOrigin + new Vector3(1.5f, -0.85f, -3f);
            Assert.Less(Vector3.Distance(inCabin, vessel.ToCabin(vessel.ToHull(inCabin))), Tolerance);
        }

        [TestCase(0f, 0f, 0f, false)]
        [TestCase(-300f, 90f, 300f, false, TestName = "En el borde del mapa")]
        [TestCase(1500f, -300f, 0f, false, TestName = "En una base")]
        public void NobodyInTheSeaIsInTheCabin(float x, float y, float z, bool expected)
        {
            Assert.AreEqual(expected, Vessel.IsInCabin(new Vector3(x, y, z)));
            Assert.IsTrue(Vessel.IsInCabin(Vessel.CabinOrigin));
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

        [TestCase(15f, 0f, 0f, true)]
        [TestCase(15.1f, 0f, 0f, false)]
        [TestCase(15.4f, 0f, 0.5f, true, TestName = "El margen amplía la distancia")]
        [TestCase(0f, 2f, 0f, true)]
        [TestCase(0f, 2.1f, 0f, false)]
        [TestCase(0f, 2.1f, 0.5f, false, TestName = "El margen no amplía la profundidad")]
        public void IsNearTheDockByDistanceAndDepth(float distance, float depth, float margin, bool expected)
        {
            var settings = ScriptableObject.CreateInstance<VesselSettings>();
            var isNear = Vessel.IsNearDock(new Vector3(distance, 0f, 0f), depth, margin, settings);
            var isNearFromBelow = Vessel.IsNearDock(new Vector3(distance, -50f, 0f), depth, margin, settings);
            Object.DestroyImmediate(settings);
            Assert.AreEqual(expected, isNear);
            Assert.AreEqual(expected, isNearFromBelow, "La altura no cuenta");
        }

        [TestCase(0f, 0f, 0f, 0f, 0f, true)]
        [TestCase(0.2f, 0f, 0f, 0f, 0f, false)]
        [TestCase(0f, 5f, 0f, 0f, 0f, false)]
        [TestCase(0f, 0f, 1f, 0f, 0f, false, TestName = "Avanzando no está atracado")]
        [TestCase(0f, 0f, 0f, 1f, 0f, false, TestName = "Girando no está atracado")]
        [TestCase(0f, 0f, 0f, 0f, 1f, false, TestName = "Subiendo no está atracado")]
        [TestCase(0f, 359.9f, 0f, 0f, 0f, true, TestName = "359,9 y 0 son casi el mismo rumbo")]
        public void IsDockedOnlyInPlaceAndStopped(float distance, float headingOffset, float forward, float turn,
            float vertical, bool expected)
        {
            var motion = new VesselMotion { Forward = forward, Turn = turn, Vertical = vertical };
            Assert.AreEqual(expected, Vessel.IsDocked(new Vector3(distance, 0f, 0f), headingOffset, motion));
        }
    }
}
