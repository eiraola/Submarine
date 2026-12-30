using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    /// <summary>Con el asset real: si cambia una capa, esto dice si el mapa sigue cabiendo.</summary>
    public sealed class WorldOriginTests
    {
        const float Margin = 3f;

        // Lo más lejos que se ha medido sin temblor con la vista inclinada.
        const float MaxDistance = 1100f;

        VesselSettings settings;

        [SetUp]
        public void SetUp() => settings = AssetDatabase.LoadAssetAtPath<VesselSettings>("Assets/_Game/Settings/VesselSettings.asset");

        [TestCase(-5f, 0)]
        [TestCase(589.9f, 0)]
        [TestCase(590f, 1)]
        [TestCase(1769.9f, 1)]
        [TestCase(1770f, 2)]
        [TestCase(3949.9f, 2)]
        [TestCase(3950f, 3)]
        [TestCase(9000f, 3)]
        public void ChangesLayerInTheTunnel(float depth, int expected) => Assert.AreEqual(expected, settings.LayerAt(depth));

        [TestCase(592.9f, 0, 0, TestName = "Bajando, antes de los 3 m")]
        [TestCase(593f, 0, 1, TestName = "Bajando, a los 3 m")]
        [TestCase(587.1f, 1, 1, TestName = "Subiendo, antes de los 3 m")]
        [TestCase(586.9f, 1, 0, TestName = "Subiendo, a los 3 m")]
        [TestCase(6040f, 0, 3, TestName = "Al mirar por alguien del fondo")]
        [TestCase(0f, 3, 0, TestName = "Por un portal a la superficie")]
        public void StaysNearTheLimit(float depth, int current, int expected) =>
            Assert.AreEqual(expected, settings.OriginLayerAt(depth, current, Margin));

        [TestCase(0, 0f)]
        [TestCase(1, 1180f)]
        [TestCase(2, 2860f)]
        [TestCase(3, 4994f)]
        public void CentersEachLayer(int layer, float expected) => Assert.AreEqual(expected, settings.OriginHeightOf(layer, Margin));

        [Test]
        public void EveryDepthIsNearTheOrigin()
        {
            for (var depth = 0f; depth <= 6040f; depth += 0.5f)
            {
                for (var current = 0; current < 4; current++)
                {
                    var height = settings.OriginHeightOf(settings.OriginLayerAt(depth, current, Margin), Margin);
                    Assert.Less(Mathf.Abs(height - depth), MaxDistance, $"A {depth} m, desde la capa {current + 1}");
                }
            }
        }
    }
}
