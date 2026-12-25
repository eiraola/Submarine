using NUnit.Framework;
using Submarine.Player;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    /// <summary>Qué rectángulo de una pared se mira y a qué distancia está. En su espacio: quien la ve está en -Z.</summary>
    public sealed class WallAimTests
    {
        const float Range = 2.5f;

        // De arriba abajo, con un hueco entre cada dos.
        static readonly Rect[] Rows =
        {
            new Rect(-0.75f, 0.1f, 1.5f, 0.2f),
            new Rect(-0.75f, -0.12f, 1.5f, 0.2f),
            new Rect(-0.75f, -0.4f, 1.5f, 0.26f)
        };

        [TestCase(0f, 0.2f, 0)]
        [TestCase(0f, 0f, 1)]
        [TestCase(0f, -0.3f, 2)]
        [TestCase(-0.74f, 0.29f, 0)]
        [TestCase(0.74f, -0.39f, 2)]
        [TestCase(0f, 0.09f, -1)]
        [TestCase(0f, -0.13f, -1)]
        [TestCase(0f, 0.35f, -1)]
        [TestCase(0f, -0.41f, -1)]
        [TestCase(0.76f, 0f, -1)]
        [TestCase(-0.76f, 0f, -1)]
        public void FindsTheRowUnderTheView(float x, float y, int expected)
        {
            var target = new Vector3(x, y, 0f);
            Assert.AreEqual(expected, Look(new Vector3(0f, 0f, -1.5f), target), "de frente");
            Assert.AreEqual(expected, Look(new Vector3(1f, 0.5f, -1.5f), target), "de lado");
        }

        [Test]
        public void IgnoresTheViewFromBehind()
        {
            Assert.AreEqual(-1, Look(new Vector3(0f, 0f, 1f), Vector3.zero));
        }

        [Test]
        public void IgnoresAViewThatDoesNotReachTheScreen()
        {
            var eyes = new Vector3(0f, 0f, -1f);
            Assert.AreEqual(-1, WallAim.RowAt(eyes, Vector3.right, Range, Rows), "paralelo");
            Assert.AreEqual(-1, WallAim.RowAt(eyes, Vector3.back, Range, Rows), "de espaldas");
        }

        // La distancia es hasta el punto mirado, no hasta la pared.
        [TestCase(0f, -2.49f, 1)]
        [TestCase(0f, -2.51f, -1)]
        [TestCase(2f, -1.49f, 1)]
        [TestCase(2f, -1.51f, -1)]
        public void ReachesTwoAndAHalfMeters(float x, float z, int expected)
        {
            Assert.AreEqual(expected, Look(new Vector3(x, 0f, z), Vector3.zero));
        }

        [Test]
        public void FindsNothingWithoutRows()
        {
            Assert.AreEqual(-1, WallAim.RowAt(Vector3.back, Vector3.forward, Range, new Rect[0]));
        }

        [TestCase(0f, 0f, -2f, 2f)]
        [TestCase(0.35f, -0.35f, -2f, 2f)]
        [TestCase(0.65f, 0f, -0.4f, 0.5f)]
        [TestCase(0f, -0.65f, 0.4f, 0.5f)]
        [TestCase(0.65f, 0.75f, 0f, 0.5f)]
        public void MeasuresToTheNearestPoint(float x, float y, float z, float expected)
        {
            Assert.AreEqual(expected, WallAim.Distance(new Vector3(x, y, z), new Vector2(0.7f, 0.7f)), 0.0001f);
        }

        static int Look(Vector3 eyes, Vector3 target)
        {
            return WallAim.RowAt(eyes, (target - eyes).normalized, Range, Rows);
        }
    }
}
