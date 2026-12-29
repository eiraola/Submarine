using System.Linq;
using NUnit.Framework;
using Submarine.Player;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    /// <summary>Las luces tenues de un jugador: la corta la ven todos y la larga, solo quien mira por sus ojos.</summary>
    public sealed class GlowTests
    {
        PlayerAvatar avatar;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<PlayerAvatar>("Assets/_Game/Prefabs/PlayerAvatar.prefab");
            avatar = Object.Instantiate(prefab, new Vector3(0f, -100f, 0f), Quaternion.identity);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(avatar.gameObject);

        Light Find(string name) => avatar.GetComponentsInChildren<Light>(true).Single(light => light.name == name);

        [Test]
        public void OnlyTheViewerHasTheFarOne([Values] bool isViewer)
        {
            avatar.PlaceBody(null, isViewer, isVisible: !isViewer);
            Assert.IsTrue(Find("Glow").enabled);
            Assert.AreEqual(isViewer, Find("Far Glow").enabled);
        }

        [Test]
        public void BothGoOutOfTheWater([Values] bool isViewer)
        {
            avatar.transform.position = new Vector3(0f, 5f, 0f);
            avatar.PlaceBody(null, isViewer, isVisible: !isViewer);
            Assert.IsFalse(Find("Glow").enabled);
            Assert.IsFalse(Find("Far Glow").enabled);
        }
    }
}
