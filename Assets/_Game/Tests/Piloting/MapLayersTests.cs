using NUnit.Framework;
using Submarine.Player;

namespace Submarine.Piloting.Tests
{
    public sealed class MapLayersTests
    {
        [TestCase(5f, 0f, -500f, 5f, TestName = "En el muelle, sobre la primera")]
        [TestCase(-300f, 0f, -500f, 0f, TestName = "Dentro de la primera")]
        [TestCase(-620f, 0f, -500f, 120f, TestName = "Bajo la primera")]
        [TestCase(-420f, -520f, -700f, 100f, TestName = "Sobre la segunda")]
        [TestCase(-512f, -520f, -700f, 8f, TestName = "En una brecha")]
        public void MeasuresToTheNearestLimit(float height, float top, float floor, float expected)
        {
            Assert.AreEqual(expected, MapLayers.DistanceTo(height, top, floor), 0.001f);
        }
    }
}
