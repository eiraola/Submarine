using NUnit.Framework;
using UnityEditor;

namespace Submarine.Loot.Tests
{
    /// <summary>Con la tabla real: también comprueba sus valores.</summary>
    public sealed class InventoryTests
    {
        const int Cog = LootSettings.Cog;
        const int Small = 1;
        const int Medium = 2;
        const int Large = 3;

        LootSettings settings;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            settings = AssetDatabase.LoadAssetAtPath<LootSettings>("Assets/_Game/Settings/LootSettings.asset");
        }

        [Test]
        public void OnlyCogsHaveValue()
        {
            Assert.AreEqual(100, settings.Items[Cog].Value);
            Assert.AreEqual(0, settings.Items[Small].Value);
            Assert.AreEqual(0, settings.Items[Medium].Value);
            Assert.AreEqual(0, settings.Items[Large].Value);
        }

        [Test]
        public void DefaultIsEmpty()
        {
            var inventory = default(Inventory);
            for (var i = 0; i < Inventory.SlotCount; i++)
            {
                Assert.IsTrue(inventory[i].IsEmpty);
            }

            Assert.AreEqual(0, inventory.Weight(settings));
            Assert.AreEqual(0, inventory.CountOf(Cog));
            Assert.IsFalse(inventory.TryRemoveOne(Cog));
            Assert.IsTrue(inventory.RemoveAt(5).IsEmpty);
        }

        [Test]
        public void EqualityIgnoresLength()
        {
            var used = Filled((Cog, 1));
            used.RemoveAt(0);
            Assert.IsTrue(used.Equals(default));
            Assert.IsFalse(Filled((Cog, 1)).Equals(default));
        }

        [Test]
        public void CogsStackByTen()
        {
            var inventory = Filled((Cog, 10), (Cog, 1));
            Assert.AreEqual(new ItemStack(Cog, 10), inventory[0]);
            Assert.AreEqual(new ItemStack(Cog, 1), inventory[1]);
        }

        [Test]
        public void FillsStacksBeforeNewSlots()
        {
            var inventory = Filled((Small, 1), (Cog, 8), (Small, 1));
            inventory.RemoveAt(0);
            Assert.AreEqual(5, inventory.Add(new ItemStack(Cog, 5), settings, 0));
            Assert.AreEqual(new ItemStack(Cog, 10), inventory[1]);
            Assert.AreEqual(new ItemStack(Cog, 3), inventory[0]);
        }

        [Test]
        public void FitsExactlyFifty()
        {
            var inventory = Filled((Large, 1), (Large, 1), (Medium, 1));
            Assert.AreEqual(50, inventory.Weight(settings));
            Assert.AreEqual(0, inventory.RoomFor(new ItemStack(Cog, 1), settings, 0, out var block));
            Assert.AreEqual(PickupBlock.TooHeavy, block);
        }

        [Test]
        public void TakesWhatFits()
        {
            var inventory = Filled((Large, 1), (Large, 1), (Small, 1));
            Assert.AreEqual(5, inventory.RoomFor(new ItemStack(Cog, 8), settings, 0, out var block));
            Assert.AreEqual(PickupBlock.TooHeavy, block);
            Assert.AreEqual(5, inventory.Add(new ItemStack(Cog, 8), settings, 0));
            Assert.AreEqual(5, inventory.CountOf(Cog));
        }

        [Test]
        public void NoSlotsWinsOverWeight()
        {
            var light = Filled((Small, 1), (Small, 1), (Small, 1), (Small, 1), (Small, 1), (Small, 1));
            light.RoomFor(new ItemStack(Cog, 1), settings, 0, out var block);
            Assert.AreEqual(PickupBlock.NoSlots, block);

            light.RoomFor(new ItemStack(Large, 1), settings, 0, out block);
            Assert.AreEqual(PickupBlock.NoSlots, block);

            light.RemoveAt(3);
            light.RoomFor(new ItemStack(Large, 1), settings, 0, out block);
            Assert.AreEqual(PickupBlock.None, block);
        }

        [Test]
        public void UsingASlotDoesNotMoveOthers()
        {
            var inventory = Filled((Cog, 10), (Small, 1), (Medium, 1));
            Assert.AreEqual(new ItemStack(Small, 1), inventory.RemoveAt(1));
            Assert.IsTrue(inventory[1].IsEmpty);
            Assert.AreEqual(new ItemStack(Medium, 1), inventory[2]);
        }

        [Test]
        public void RemovesOneByOne()
        {
            var inventory = Filled((Cog, 10), (Cog, 2));
            for (var left = 11; left >= 0; left--)
            {
                Assert.IsTrue(inventory.TryRemoveOne(Cog));
                Assert.AreEqual(left, inventory.CountOf(Cog));
            }

            Assert.IsFalse(inventory.TryRemoveOne(Cog));
            Assert.IsTrue(inventory.Equals(default));
        }

        [Test]
        public void RemovesEveryCogAndLeavesTheTanksInPlace()
        {
            var inventory = Filled((Small, 1), (Cog, 12), (Medium, 1));
            var cogs = inventory.RemoveAll(Cog);
            Assert.AreEqual(12, cogs.CountOf(Cog));
            Assert.AreEqual(0, cogs.CountOf(Small) + cogs.CountOf(Medium));
            Assert.AreEqual(0, inventory.CountOf(Cog));
            Assert.AreEqual(new ItemStack(Small, 1), inventory[0]);
            Assert.AreEqual(new ItemStack(Medium, 1), inventory[3]);
        }

        [Test]
        public void RemovingFromAnEmptyInventoryGivesNothing()
        {
            var inventory = default(Inventory);
            Assert.IsTrue(inventory.RemoveAll(Cog).Equals(default));
        }

        [Test]
        public void WholeWreckDoesNotFit()
        {
            var inventory = Filled((Cog, 15), (Small, 1), (Small, 1), (Small, 1), (Medium, 1));
            Assert.AreEqual(0, inventory.RoomFor(new ItemStack(Large, 1), settings, 0, out var block));
            Assert.AreEqual(PickupBlock.NoSlots, block);
        }

        // Con 38 de un cuerpo quedan 12.

        [Test]
        public void ExtraWeightTakesRoom()
        {
            var inventory = Filled((Cog, 5));
            Assert.AreEqual(10, inventory.RoomFor(new ItemStack(Cog, 10), settings, 0, out var block));
            Assert.AreEqual(PickupBlock.None, block);
            Assert.AreEqual(7, inventory.RoomFor(new ItemStack(Cog, 10), settings, 38, out block));
            Assert.AreEqual(PickupBlock.TooHeavy, block);
            Assert.AreEqual(7, inventory.Add(new ItemStack(Cog, 10), settings, 38));
            Assert.AreEqual(12, inventory.Weight(settings));
        }

        [Test]
        public void NothingFitsWhileOverweight()
        {
            var inventory = Filled((Cog, 20));
            Assert.AreEqual(0, inventory.Add(new ItemStack(Cog, 1), settings, 38));
            Assert.AreEqual(20, inventory.CountOf(Cog));
        }

        [Test]
        public void ExcessKeepsEverythingThatFits()
        {
            var inventory = Filled((Cog, 10));
            Assert.IsTrue(inventory.TakeExcess(12, settings).Equals(default));
            Assert.AreEqual(new ItemStack(Cog, 10), inventory[0]);

            var full = Filled((Cog, 12));
            Assert.IsTrue(full.TakeExcess(12, settings).Equals(default));
            Assert.AreEqual(12, full.CountOf(Cog));

            var empty = default(Inventory);
            Assert.IsTrue(empty.TakeExcess(12, settings).Equals(default));
            Assert.IsTrue(empty.Equals(default));
        }

        [Test]
        public void ExcessSplitsAStack()
        {
            var inventory = Filled((Cog, 15));
            var excess = inventory.TakeExcess(12, settings);
            Assert.AreEqual(new ItemStack(Cog, 10), inventory[0]);
            Assert.AreEqual(new ItemStack(Cog, 2), inventory[1]);
            Assert.AreEqual(3, excess.CountOf(Cog));
            Assert.AreEqual(3, excess.Weight(settings));
        }

        [Test]
        public void ExcessSkipsWhatNeverFits()
        {
            var inventory = Filled((Large, 1), (Cog, 10));
            var excess = inventory.TakeExcess(12, settings);
            Assert.IsTrue(inventory[0].IsEmpty);
            Assert.AreEqual(new ItemStack(Cog, 10), inventory[1]);
            Assert.AreEqual(1, excess.CountOf(Large));
            Assert.AreEqual(0, excess.CountOf(Cog));
        }

        [Test]
        public void TrunkTakesTwentyCogs()
        {
            Assert.AreEqual(1, Trunk.RoomFor(19, settings));
            Assert.AreEqual(0, Trunk.RoomFor(20, settings));
        }

        Inventory Filled(params (int item, int count)[] stacks)
        {
            var inventory = default(Inventory);
            foreach (var (item, count) in stacks)
            {
                Assert.AreEqual(count, inventory.Add(new ItemStack(item, count), settings, 0));
            }

            return inventory;
        }
    }
}
