using NUnit.Framework;
using Submarine.Player;
using UnityEditor;

namespace Submarine.Piloting.Tests
{
    /// <summary>El agua de cada capa.</summary>
    public sealed class WaterViewTests
    {
        const string SettingsPath = "Assets/_Game/Settings/VesselSettings.asset";

        [TestCase(0f, 0f)]
        [TestCase(515f, 0f)]
        [TestCase(520f, 0.5f)]
        [TestCase(525f, 1f)]
        [TestCase(700f, 1f)]
        public void TheWaterChangesAroundTheLayerLimit(float depth, float expected)
        {
            var settings = AssetDatabase.LoadAssetAtPath<VesselSettings>(SettingsPath);
            Assert.AreEqual(expected, WaterView.SecondLayerShare(depth, settings.SecondLayerDepth, 5f), 0.0001f);
        }
    }
}
