using NUnit.Framework;
using Submarine.Loot;
using Submarine.Player;
using Submarine.UI;
using UnityEditor;

namespace Submarine.Piloting.Tests
{
    public sealed class KitchenTextTests
    {
        const int Tuna = 5;

        LootSettings loot;
        DiverSettings diver;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            loot = AssetDatabase.LoadAssetAtPath<LootSettings>("Assets/_Game/Settings/LootSettings.asset");
            diver = AssetDatabase.LoadAssetAtPath<DiverSettings>("Assets/_Game/Settings/DiverSettings.asset");
        }

        [TestCase(0, "Cebo 30 s · Distrae a los tiburones")]
        [TestCase(1, "Cebo 75 s · Distrae a los tiburones")]
        [TestCase(2, "Cebo 3 min · Distrae a los tiburones")]
        [TestCase(3, "Plato resistencia · 3 min a medio daño")]
        [TestCase(4, "Plato nado 30 s · Nadas un 30 % más")]
        [TestCase(5, "Plato nado 90 s · Nadas un 30 % más")]
        public void EachRowTellsWhatItIsFor(int recipe, string expected)
        {
            Assert.AreEqual(expected, KitchenText.Recipe(loot.Items[loot.Recipes[recipe].Result.Item], diver));
        }

        [TestCase(2, 1, "Atún 2/2 · Alga 1/1")]
        [TestCase(1, 0, "Atún 1/2, falta 1 · Alga 0/1, falta 1")]
        [TestCase(0, 3, "Atún 0/2, faltan 2 · Alga 3/1")]
        public void IngredientsTellWhatIsMissing(int tuna, int seaweed, string expected)
        {
            var items = default(Inventory);
            items.Add(new ItemStack(Tuna, tuna), loot, 6, 50);
            items.Add(new ItemStack(LootSettings.Seaweed, seaweed), loot, 6, 50);
            Assert.AreEqual(expected, KitchenText.Ingredients(loot.Recipes[1], items, loot));
        }

        [Test]
        public void EffectsShowWhatIsLeft()
        {
            Assert.AreEqual("Nado +30 %: 1:12", KitchenText.SwimEffect(72, diver));
            Assert.AreEqual("Resistencia: 2:45", KitchenText.ResistanceEffect(165));
        }

        [TestCase(30.1f, 30)]
        [TestCase(0.2f, 1)]
        [TestCase(0f, 0)]
        public void ZeroIsOnlyShownWhenItEnds(float left, int expected)
        {
            Assert.AreEqual(expected, KitchenText.Seconds(left));
        }

        [Test]
        public void FoodSpeedsUpAndHalvesHits()
        {
            Assert.AreEqual(1.3f, diver.FoodSwimFactor);
            Assert.AreEqual(0.5f, diver.FoodHitFactor);
        }

        [TestCase(ActionNotice.EatInWater, "Úsala en el agua")]
        [TestCase(ActionNotice.LongerEffect, "Ya tienes un efecto más largo")]
        public void RefusedFoodTellsWhy(ActionNotice notice, string expected)
        {
            Assert.AreEqual(expected, ExpeditionHudText.Notice(notice, 20, 50, 10));
        }
    }
}
