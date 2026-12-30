using NUnit.Framework;
using Submarine.Player;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    /// <summary>Las salas del submarino y dónde queda en ellas un cuerpo.</summary>
    public sealed class RoomTests
    {
        VesselSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<VesselSettings>("Assets/_Game/Settings/VesselSettings.asset");
        }

        // El centro de cada sala, más allá de sus extremos y a los dos lados de cada tabique.
        [TestCase(6f, Room.Cabin)]
        [TestCase(2f, Room.Cabin)]
        [TestCase(-0.99f, Room.Cabin)]
        [TestCase(-1.01f, Room.Cargo)]
        [TestCase(-4f, Room.Cargo)]
        [TestCase(-6.99f, Room.Cargo)]
        [TestCase(-7.01f, Room.Infirmary)]
        [TestCase(-9f, Room.Infirmary)]
        [TestCase(-10.99f, Room.Infirmary)]
        [TestCase(-11.01f, Room.Kitchen)]
        [TestCase(-13f, Room.Kitchen)]
        [TestCase(-14.99f, Room.Kitchen)]
        [TestCase(-15.01f, Room.Machines)]
        [TestCase(-18f, Room.Machines)]
        [TestCase(-20.99f, Room.Machines)]
        [TestCase(-21.01f, Room.Quarters)]
        [TestCase(-23f, Room.Quarters)]
        [TestCase(-26f, Room.Quarters)]
        public void FindsRoom(float z, Room expected) => Assert.AreEqual(expected, settings.RoomAt(z));

        // En la cabina, siempre en el mismo sitio: entre el periscopio y el tabique.
        [TestCase(5.5f, 0.1f)]
        [TestCase(-0.9f, 0.1f)]
        [TestCase(-1.1f, -2.2f)]
        [TestCase(-4f, -4f)]
        [TestCase(-6.9f, -5.8f)]
        [TestCase(-7.1f, -8.2f)]
        [TestCase(-10.9f, -9.8f)]
        [TestCase(-11.1f, -12.2f)]
        [TestCase(-14.9f, -13.8f)]
        [TestCase(-15.1f, -16.2f)]
        [TestCase(-20.9f, -19.8f)]
        [TestCase(-21.1f, -22.2f)]
        [TestCase(-24.9f, -23.8f)]
        public void BodyStaysInItsRoomAwayFromWalls(float z, float expected)
        {
            var place = Bodies.ClampToRoom(new Vector3(-1.6f, 998.6f, z), settings);

            Assert.AreEqual(expected, place.z, 0.001f);
            Assert.AreEqual(Vessel.CabinOrigin.x - 0.1f, place.x);
            Assert.AreEqual(998.6f, place.y);
            Assert.AreEqual(settings.RoomAt(z), settings.RoomAt(place.z));
        }

        [Test]
        public void InteriorHoldsEveryRoom()
        {
            Assert.IsTrue(settings.Interior.Contains(new Vector3(2.4f, 2.8f, settings.RangeOf(Room.Cabin).y)));
            Assert.IsTrue(settings.Interior.Contains(new Vector3(-2.4f, -0.9f, settings.RangeOf(Room.Quarters).x)));
        }
    }
}
