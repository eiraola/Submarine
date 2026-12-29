using System.Reflection;
using NUnit.Framework;
using Submarine.Player;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    public sealed class BodyEntryTests
    {
        static BodyEntry Create() => new BodyEntry
        {
            Id = 1,
            Name = "Ana",
            OwnerId = 1,
            CarrierId = Seat.Nobody,
            Position = new Vector3(1f, -250f, 3f),
            Rotation = Quaternion.identity,
            Deadline = 700
        };

        // Netcode no envía un cambio que Equals no vea.
        [Test]
        public void EqualsSeesEveryField()
        {
            Assert.IsTrue(Create().Equals(Create()));
            AssertDiffers(nameof(BodyEntry.Id), (ushort)2);
            AssertDiffers(nameof(BodyEntry.Name), new Unity.Collections.FixedString64Bytes("Beto"));
            AssertDiffers(nameof(BodyEntry.OwnerId), Seat.Nobody);
            AssertDiffers(nameof(BodyEntry.CarrierId), 2ul);
            AssertDiffers(nameof(BodyEntry.Position), new Vector3(1f, -250f, 3.001f));
            AssertDiffers(nameof(BodyEntry.Rotation), Quaternion.Euler(0f, 1f, 0f));
            AssertDiffers(nameof(BodyEntry.Deadline), double.PositiveInfinity);

            // Un campo nuevo obliga a añadirlo aquí y en Equals.
            Assert.AreEqual(7, typeof(BodyEntry).GetFields(BindingFlags.Public | BindingFlags.Instance).Length);
        }

        static void AssertDiffers(string field, object value)
        {
            object changed = Create();
            typeof(BodyEntry).GetField(field).SetValue(changed, value);
            Assert.IsFalse(Create().Equals((BodyEntry)changed), field);
        }

        [Test]
        public void KnowsWhoCarriesItAndIfItIsRescued()
        {
            var body = Create();
            Assert.IsFalse(body.IsCarried);
            Assert.IsFalse(body.IsRescued);

            // 0 es el anfitrión.
            body.CarrierId = 0;
            body.Deadline = double.PositiveInfinity;
            Assert.IsTrue(body.IsCarried);
            Assert.IsTrue(body.IsRescued);
            Assert.IsTrue(body.Equals(body));
        }

        // Lo que queda libre con cada nivel de carga: 12, 15, 17, 20 y 22.
        [TestCase(1, 38)]
        [TestCase(2, 45)]
        [TestCase(3, 53)]
        [TestCase(4, 60)]
        [TestCase(5, 68)]
        public void WeighsThreeQuartersOfWhatTheSuitCarries(int level, int expected)
        {
            var diver = AssetDatabase.LoadAssetAtPath<DiverSettings>("Assets/_Game/Settings/DiverSettings.asset");
            Assert.AreEqual(expected, diver.BodyWeightOf(diver.SuitWeights[level - 1]));
            Assert.AreEqual(600f, diver.BodyTime);
        }
    }
}
