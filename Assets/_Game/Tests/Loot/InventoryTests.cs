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
        const int Treasure = LootSettings.Treasure;

        // Los del traje inicial.
        const int Slots = 6;
        const int MaxWeight = 50;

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
            Assert.AreEqual(0, settings.Items[Treasure].Value, "Se vende ya convertido");
        }

        [Test]
        public void TheTreasureWeighsTwentyAndIsWorthTenCogs()
        {
            Assert.AreEqual(1, settings.Items[Cog].Cogs);
            Assert.AreEqual(0, settings.Items[Small].Cogs + settings.Items[Medium].Cogs + settings.Items[Large].Cogs);
            Assert.AreEqual(10, settings.Items[Treasure].Cogs);
            Assert.AreEqual(20, settings.Items[Treasure].Weight);
            Assert.AreEqual(1, settings.Items[Treasure].StackSize);
            Assert.AreEqual(0f, settings.Items[Treasure].OxygenShare);
            Assert.AreEqual(13, Filled((Cog, 3), (Treasure, 1), (Small, 1)).CountCogs(settings));
        }

        [Test]
        public void EveryItemHasAViewAndFitsInAnEmptyInventory()
        {
            Assert.AreEqual(28, settings.Items.Count);
            for (var i = 0; i < settings.Items.Count; i++)
            {
                Assert.IsNotNull(settings.Items[i].View, settings.Items[i].Name);
                Assert.AreEqual(1, Filled((i, 1)).CountOf(i), settings.Items[i].Name);
            }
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
            Assert.AreEqual(5, inventory.Add(new ItemStack(Cog, 5), settings, Slots, MaxWeight));
            Assert.AreEqual(new ItemStack(Cog, 10), inventory[1]);
            Assert.AreEqual(new ItemStack(Cog, 3), inventory[0]);
        }

        [Test]
        public void FitsExactlyFifty()
        {
            var inventory = Filled((Large, 1), (Large, 1), (Medium, 1));
            Assert.AreEqual(50, inventory.Weight(settings));
            Assert.AreEqual(0, inventory.RoomFor(new ItemStack(Cog, 1), settings, Slots, MaxWeight, out var block));
            Assert.AreEqual(PickupBlock.TooHeavy, block);
        }

        [Test]
        public void TheBestSuitUsesTenSlotsAndNinety()
        {
            var inventory = default(Inventory);
            for (var i = 0; i < 10; i++)
            {
                Assert.AreEqual(1, inventory.Add(new ItemStack(Small, 1), settings, 10, 90));
            }

            Assert.AreEqual(new ItemStack(Small, 1), inventory[9]);
            Assert.AreEqual(0, inventory.Add(new ItemStack(Cog, 1), settings, 10, 90));
            for (var i = 0; i < 4; i++)
            {
                inventory.RemoveAt(i);
                Assert.AreEqual(1, inventory.Add(new ItemStack(i < 2 ? Large : Medium, 1), settings, 10, 90));
            }

            Assert.AreEqual(90, inventory.Weight(settings));
            inventory.RoomFor(new ItemStack(Cog, 1), settings, 10, 90, out var block);
            Assert.AreEqual(PickupBlock.NoSlots, block);
        }

        [Test]
        public void SlotsTheSuitDoesNotHaveStayEmpty()
        {
            var inventory = Filled((Small, 1), (Small, 1), (Small, 1), (Small, 1), (Small, 1), (Small, 1));
            Assert.AreEqual(0, inventory.Add(new ItemStack(Cog, 3), settings, Slots, MaxWeight));
            Assert.AreEqual(3, inventory.Add(new ItemStack(Cog, 3), settings, Slots + 1, MaxWeight));
            Assert.AreEqual(new ItemStack(Cog, 3), inventory[6]);
        }

        [Test]
        public void AShorterListLeavesTheRestEmpty()
        {
            var inventory = new Inventory(new[] { default, new ItemStack(Cog, 7), default, default, default, new ItemStack(Small, 1) });
            Assert.AreEqual(new ItemStack(Small, 1), inventory[5]);
            Assert.IsTrue(inventory[9].IsEmpty);
            Assert.AreEqual(3, inventory.Add(new ItemStack(Cog, 3), settings, 10, 90));
            Assert.AreEqual(new ItemStack(Cog, 10), inventory[1]);
        }

        [Test]
        public void TakesWhatFits()
        {
            var inventory = Filled((Large, 1), (Large, 1), (Small, 1));
            Assert.AreEqual(5, inventory.RoomFor(new ItemStack(Cog, 8), settings, Slots, MaxWeight, out var block));
            Assert.AreEqual(PickupBlock.TooHeavy, block);
            Assert.AreEqual(5, inventory.Add(new ItemStack(Cog, 8), settings, Slots, MaxWeight));
            Assert.AreEqual(5, inventory.CountOf(Cog));
        }

        [Test]
        public void NoSlotsWinsOverWeight()
        {
            var light = Filled((Small, 1), (Small, 1), (Small, 1), (Small, 1), (Small, 1), (Small, 1));
            light.RoomFor(new ItemStack(Cog, 1), settings, Slots, MaxWeight, out var block);
            Assert.AreEqual(PickupBlock.NoSlots, block);

            light.RoomFor(new ItemStack(Large, 1), settings, Slots, MaxWeight, out block);
            Assert.AreEqual(PickupBlock.NoSlots, block);

            light.RemoveAt(3);
            light.RoomFor(new ItemStack(Large, 1), settings, Slots, MaxWeight, out block);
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
            Assert.AreEqual(0, inventory.RoomFor(new ItemStack(Large, 1), settings, Slots, MaxWeight, out var block));
            Assert.AreEqual(PickupBlock.NoSlots, block);
        }

        // Con 38 de un cuerpo quedan 12.

        [Test]
        public void ExtraWeightTakesRoom()
        {
            var inventory = Filled((Cog, 5));
            Assert.AreEqual(10, inventory.RoomFor(new ItemStack(Cog, 10), settings, Slots, MaxWeight, out var block));
            Assert.AreEqual(PickupBlock.None, block);
            Assert.AreEqual(7, inventory.RoomFor(new ItemStack(Cog, 10), settings, Slots, MaxWeight - 38, out block));
            Assert.AreEqual(PickupBlock.TooHeavy, block);
            Assert.AreEqual(7, inventory.Add(new ItemStack(Cog, 10), settings, Slots, MaxWeight - 38));
            Assert.AreEqual(12, inventory.Weight(settings));
        }

        [Test]
        public void NothingFitsWhileOverweight()
        {
            var inventory = Filled((Cog, 20));
            Assert.AreEqual(0, inventory.Add(new ItemStack(Cog, 1), settings, Slots, MaxWeight - 38));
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
            var inventory = Filled((Cog, 2));
            Assert.IsTrue(Trunk.TryChoose(inventory, 19, settings, out _));
            Assert.IsFalse(Trunk.TryChoose(inventory, 20, settings, out _));
        }

        // Como el bucle del jugador y el de los ausentes: hasta que no queda nada que quepa.
        [TestCase(10, 0, 1, "T", TestName = "Diez huecos, un tesoro")]
        [TestCase(9, 0, 1, "", TestName = "Nueve huecos, un tesoro")]
        [TestCase(0, 0, 1, "", TestName = "Lleno, un tesoro")]
        [TestCase(10, 3, 1, "T", TestName = "Diez huecos, tesoro y ruedas")]
        [TestCase(12, 3, 1, "Trr", TestName = "Doce huecos, tesoro y ruedas")]
        [TestCase(9, 3, 1, "rrr", TestName = "Nueve huecos, tesoro y ruedas")]
        [TestCase(0, 3, 1, "", TestName = "Lleno, tesoro y ruedas")]
        [TestCase(10, 12, 0, "rrrrrrrrrr", TestName = "Diez huecos, solo ruedas")]
        [TestCase(9, 3, 0, "rrr", TestName = "Nueve huecos, solo ruedas")]
        [TestCase(0, 3, 0, "", TestName = "Lleno, solo ruedas")]
        [TestCase(20, 1, 2, "TT", TestName = "Vacío, dos tesoros")]
        [TestCase(19, 0, 2, "T", TestName = "Diecinueve huecos, dos tesoros")]
        public void TheTreasureIsStoredFirstAndTheLoopEnds(int room, int cogs, int treasures, string expected)
        {
            const int limit = 50;
            var inventory = Filled((Cog, cogs), (Treasure, treasures), (Small, 1));
            var owned = inventory.CountCogs(settings);
            var trunk = settings.TrunkCapacity - room;
            var stored = string.Empty;
            while (Trunk.TryChoose(inventory, trunk, settings, out var item))
            {
                Assert.IsTrue(inventory.TryRemoveOne(item));
                trunk += settings.Items[item].Cogs;
                stored += item == Treasure ? "T" : "r";
                Assert.Less(stored.Length, limit, "No termina");
            }

            Assert.AreEqual(expected, stored);
            Assert.LessOrEqual(trunk, settings.TrunkCapacity);
            Assert.AreEqual(owned + settings.TrunkCapacity - room, trunk + inventory.CountCogs(settings), "Ni se pierde ni se duplica");
            Assert.AreEqual(1, inventory.CountOf(Small));
        }

        [Test]
        public void ABodyMakesTheTreasureFall()
        {
            var inventory = Filled((Treasure, 1), (Cog, 5));
            var excess = inventory.TakeExcess(12, settings);
            Assert.AreEqual(1, excess.CountOf(Treasure));
            Assert.AreEqual(5, inventory.CountOf(Cog));
        }

        Inventory Filled(params (int item, int count)[] stacks)
        {
            var inventory = default(Inventory);
            foreach (var (item, count) in stacks)
            {
                Assert.AreEqual(count, inventory.Add(new ItemStack(item, count), settings, Slots, MaxWeight));
            }

            return inventory;
        }
    }
}
