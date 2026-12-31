using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Loot.Tests
{
    /// <summary>El botín de cada fosa se queda en ella.</summary>
    public sealed class LootFieldTests
    {
        LootField field;
        NetworkList<LootEntry> entries;

        [SetUp]
        public void SetUp()
        {
            field = new GameObject().AddComponent<LootField>();

            // Fuera de Play no hay Awake, que es donde se crea.
            entries = new NetworkList<LootEntry>();
            typeof(LootField).GetField("entries", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(field, entries);
            field.Restore(new List<LootEntry> { Create(0, 1f), Create(1, 2f), Create(0, 3f), Create(1, 4f) }, 0);
        }

        [TearDown]
        public void TearDown()
        {
            entries.Dispose();
            Object.DestroyImmediate(field.gameObject);
        }

        [Test]
        public void OnlyTheLootOfTheLoadedTrenchIsThere()
        {
            CollectionAssert.AreEquivalent(new[] { 1f, 3f }, ListShown());
            field.ShowLayer(1);
            CollectionAssert.AreEquivalent(new[] { 2f, 4f }, ListShown());
            Assert.AreEqual(4, field.ListAll().Count);
        }

        [Test]
        public void ComingBackFindsItAsItWasLeft()
        {
            field.Take(field[0].Id, 1);
            field.Refill(new[] { Create(0, 50f) });
            var left = List();
            field.ShowLayer(1);
            field.Take(field[1].Id, 1);
            var leftBelow = List();
            for (var i = 0; i < 5; i++)
            {
                field.ShowLayer(0);
                CollectionAssert.AreEquivalent(left, List());
                field.ShowLayer(1);
                CollectionAssert.AreEquivalent(leftBelow, List());
            }

            Assert.AreEqual(3, field.ListAll().Count);
            Assert.AreEqual(3, field.ListAll().Select(entry => entry.Id).Distinct().Count());
        }

        // Lo que se guarda y se vuelve a abrir.
        [Test]
        public void RestoringEverythingKeepsEachThingInItsTrench()
        {
            field.ShowLayer(1);
            field.Restore(field.ListAll(), 0);
            CollectionAssert.AreEquivalent(new[] { 1f, 3f }, ListShown());
            field.ShowLayer(1);
            CollectionAssert.AreEquivalent(new[] { 2f, 4f }, ListShown());
        }

        List<LootEntry> List() => Enumerable.Range(0, field.Count).Select(i => field[i]).ToList();

        List<float> ListShown() => List().Select(entry => entry.Position.x).ToList();

        static LootEntry Create(byte layer, float x) =>
            new LootEntry { Stack = new ItemStack(LootSettings.Cog, 1), Position = new Vector3(x, 0f, 0f), Layer = layer };
    }
}
