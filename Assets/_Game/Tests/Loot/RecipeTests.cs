using NUnit.Framework;
using UnityEditor;

namespace Submarine.Loot.Tests
{
    /// <summary>La cocina, con la tabla real: también comprueba sus valores.</summary>
    public sealed class RecipeTests
    {
        const int Tuna = 5;
        const int Seaweed = LootSettings.Seaweed;
        const int Shell = LootSettings.Shell;

        // Los del traje inicial.
        const int Slots = 6;
        const int MaxWeight = 50;

        LootSettings settings;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            settings = AssetDatabase.LoadAssetAtPath<LootSettings>("Assets/_Game/Settings/LootSettings.asset");
        }

        [TestCase(Tuna, "Atún", 5, 3)]
        [TestCase(Seaweed, "Alga", 1, 10)]
        [TestCase(Shell, "Concha", 1, 10)]
        [TestCase(8, "Cebo 30 s", 5, 1, ItemEffect.Bait, 30f)]
        [TestCase(9, "Cebo 75 s", 5, 1, ItemEffect.Bait, 75f)]
        [TestCase(10, "Cebo 3 min", 5, 1, ItemEffect.Bait, 180f)]
        [TestCase(11, "Plato resistencia", 2, 3, ItemEffect.Resistance, 180f)]
        [TestCase(12, "Plato nado 30 s", 2, 3, ItemEffect.Swim, 30f)]
        [TestCase(13, "Plato nado 90 s", 2, 3, ItemEffect.Swim, 90f)]
        public void EachItemHasItsPileAndItsEffect(int index, string name, int weight, int stackSize,
            ItemEffect effect = ItemEffect.None, float time = 0f)
        {
            var item = settings.Items[index];
            Assert.AreEqual(name, item.Name);
            Assert.AreEqual(weight, item.Weight);
            Assert.AreEqual(stackSize, item.StackSize);
            Assert.AreEqual(effect, item.Effect);
            Assert.AreEqual(time, item.EffectTime);
            Assert.AreEqual(0f, item.Value + item.Cogs + item.OxygenShare, "Ni se vende ni da oxígeno");
            Assert.IsNotNull(item.View);
        }

        [TestCase(0, 1, 1, 0, 8)]
        [TestCase(1, 2, 1, 0, 9)]
        [TestCase(2, 3, 1, 0, 10)]
        [TestCase(3, 1, 0, 0, 11)]
        [TestCase(4, 1, 0, 1, 12)]
        [TestCase(5, 2, 0, 1, 13)]
        public void EachRecipeSpendsItsIngredients(int index, int tuna, int seaweed, int shell, int result)
        {
            var before = Filled((Tuna, tuna), (Seaweed, seaweed), (Shell, shell));
            Assert.IsTrue(before.TryCook(settings.Recipes[index], settings, Slots, MaxWeight, out var after));
            Assert.AreEqual(Filled((result, 1)).Weight(settings), after.Weight(settings));
            Assert.AreEqual(1, after.CountOf(result));
            Assert.AreEqual(tuna, before.CountOf(Tuna), "El de antes no cambia");
        }

        [TestCase(0, 1, 0, 0)]
        [TestCase(1, 1, 1, 0)]
        [TestCase(2, 2, 1, 0)]
        [TestCase(3, 0, 1, 1)]
        [TestCase(4, 1, 1, 0)]
        [TestCase(5, 1, 0, 1)]
        public void NothingIsSpentIfSomethingIsMissing(int index, int tuna, int seaweed, int shell)
        {
            var before = Filled((Tuna, tuna), (Seaweed, seaweed), (Shell, shell));
            Assert.IsFalse(before.HasIngredients(settings.Recipes[index]));
            Assert.IsFalse(before.TryCook(settings.Recipes[index], settings, Slots, MaxWeight, out var after));
            Assert.AreEqual(before, after);
        }

        [Test]
        public void NothingIsSpentWithoutRoomForTheResult()
        {
            // Sobran un atún y un alga: no queda ningún espacio libre.
            var before = Filled((Tuna, 2), (Seaweed, 2), (1, 1), (1, 1), (1, 1), (1, 1));
            Assert.IsFalse(before.TryCook(settings.Recipes[0], settings, Slots, MaxWeight, out var after));
            Assert.AreEqual(before, after);
        }

        [Test]
        public void TheResultCanTakeThePlaceOfItsIngredients()
        {
            var before = Filled((Tuna, 1), (Seaweed, 2), (1, 1), (1, 1), (1, 1), (1, 1));
            Assert.IsTrue(before.TryCook(settings.Recipes[0], settings, Slots, MaxWeight, out var after));
            Assert.AreEqual(1, after.CountOf(8));
            Assert.AreEqual(1, after.CountOf(Seaweed));
        }

        [Test]
        public void ThreePlatesShareASlotAndAreSpentOneByOne()
        {
            var inventory = Filled((12, 3));
            Assert.AreEqual(3, inventory[0].Count);
            inventory.RemoveOneAt(0);
            Assert.AreEqual(2, inventory[0].Count);
            inventory.RemoveOneAt(0);
            inventory.RemoveOneAt(0);
            Assert.IsTrue(inventory[0].IsEmpty);
        }

        Inventory Filled(params (int Item, int Count)[] stacks)
        {
            var inventory = default(Inventory);
            foreach (var (item, count) in stacks)
            {
                if (count > 0)
                {
                    Assert.AreEqual(count, inventory.Add(new ItemStack(item, count), settings, Slots, MaxWeight));
                }
            }

            return inventory;
        }
    }
}
