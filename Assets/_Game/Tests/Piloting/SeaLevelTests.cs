using NUnit.Framework;
using Submarine.World;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    /// <summary>Cada fosa tiene sus alturas, pero la profundidad sigue siendo una sola.</summary>
    public sealed class SeaLevelTests
    {
        [TearDown]
        public void Restore() => SeaLevel.Height = 0f;

        [TestCase(0, 0f, 0f, TestName = "La superficie")]
        [TestCase(0, -500f, 500f, TestName = "El fondo de la primera")]
        [TestCase(1, 500f, 500f, TestName = "El techo de la segunda")]
        [TestCase(1, 0f, 1000f, TestName = "El centro de la segunda")]
        [TestCase(1, -500f, 1500f, TestName = "El fondo de la segunda")]
        [TestCase(2, 1000f, 1500f, TestName = "El techo de la tercera")]
        [TestCase(2, -1000f, 3500f, TestName = "El fondo de la tercera")]
        [TestCase(3, 1000f, 3500f, TestName = "El techo de la cuarta")]
        [TestCase(3, -1000f, 5500f, TestName = "El fondo de la cuarta")]
        public void TheDepthGoesOnFromOneTrenchToTheNext(int layer, float height, float depth)
        {
            var settings = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
            SeaLevel.Height = settings.GetSurface(layer);
            Assert.AreEqual(depth, SeaLevel.DepthOf(new Vector3(120f, height, -40f)));
            Assert.AreEqual(height, SeaLevel.HeightAt(depth));
        }
    }
}
