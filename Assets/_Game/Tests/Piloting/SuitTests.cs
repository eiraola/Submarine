using System;
using NUnit.Framework;
using Submarine.Player;
using Submarine.UI;
using UnityEditor;

namespace Submarine.Piloting.Tests
{
    /// <summary>Los niveles del traje, con las tablas reales.</summary>
    public sealed class SuitTests
    {
        DiverSettings diver;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            diver = AssetDatabase.LoadAssetAtPath<DiverSettings>("Assets/_Game/Settings/DiverSettings.asset");
        }

        [Test]
        public void DefaultIsTheInitialSuit()
        {
            var suit = default(SuitLevels);
            Assert.IsTrue(suit.IsValid());
            for (var line = Upgrade.Cargo; line <= Upgrade.HarpoonSpeed; line++)
            {
                Assert.AreEqual(1, suit.LevelOf(line));
            }
        }

        [Test]
        public void ChangingALineLeavesTheOthers()
        {
            for (var line = Upgrade.Cargo; line <= Upgrade.HarpoonSpeed; line++)
            {
                var suit = default(SuitLevels).With(Upgrade.Oxygen, 4).With(line, 5).With(line, 3);
                Assert.IsTrue(suit.IsValid());
                Assert.AreEqual(3, suit.LevelOf(line));
                for (var other = Upgrade.Cargo; other <= Upgrade.HarpoonSpeed; other++)
                {
                    if (other != line)
                    {
                        Assert.AreEqual(other == Upgrade.Oxygen ? 4 : 1, suit.LevelOf(other));
                    }
                }
            }
        }

        [Test]
        public void ALevelOverTheTableIsNotValid()
        {
            Assert.IsTrue(default(SuitLevels).With(Upgrade.HarpoonSpeed, SuitLevels.MaxLevel).IsValid());
            Assert.IsFalse(default(SuitLevels).With(Upgrade.HarpoonSpeed, SuitLevels.MaxLevel + 1).IsValid());
        }

        [Test]
        public void OnlyTheSuitLinesAreLines()
        {
            foreach (Upgrade upgrade in Enum.GetValues(typeof(Upgrade)))
            {
                Assert.AreEqual(upgrade > Upgrade.Periscope, SuitLevels.IsLine(upgrade));
            }
        }

        [Test]
        public void TheAssetHasTheAgreedTables()
        {
            CollectionAssert.AreEqual(new[] { 6, 7, 8, 9, 10 }, diver.SuitSlots);
            CollectionAssert.AreEqual(new[] { 50, 60, 70, 80, 90 }, diver.SuitWeights);
            CollectionAssert.AreEqual(new[] { 300f, 330f, 360f, 390f, 420f }, diver.SuitOxygenTimes);
            CollectionAssert.AreEqual(new[] { 2.5f, 2.7f, 2.9f, 3.1f, 3.3f }, diver.SuitSwimSpeeds);
            CollectionAssert.AreEqual(new[] { 60f, 54f, 48f, 42f, 36f }, diver.SuitHitLosses);
            CollectionAssert.AreEqual(new[] { 8f, 7f, 6f, 5f, 4f }, diver.SuitHarpoonWaits);
            CollectionAssert.AreEqual(new[] { 15f, 20f, 25f, 30f, 35f }, diver.SuitHarpoonSpeeds);
            CollectionAssert.AreEqual(new[] { 50, 75, 100, 125 }, diver.SuitPrices);
        }

        // Todo se vende. Lo que no existe solo llega desde un cliente manipulado.
        [TestCase(Upgrade.Speed, true)]
        [TestCase(Upgrade.SuitStation, true)]
        [TestCase(Upgrade.Cargo, true)]
        [TestCase(Upgrade.Armor, true)]
        [TestCase(Upgrade.Depth, true)]
        [TestCase(Upgrade.Kitchen, true)]
        [TestCase(Upgrade.Periscope, true)]
        [TestCase(Upgrade.HarpoonWait, true)]
        [TestCase(Upgrade.HarpoonSpeed, true)]
        [TestCase((Upgrade)200, false)]
        public void SellsOnlyWhatExists(Upgrade upgrade, bool expected) => Assert.AreEqual(expected, Store.IsOnSale(upgrade));

        [TestCase(Upgrade.Cargo, 1, "Carga · 1/5", "Espacios 6 → 7 · Peso 50 → 60")]
        [TestCase(Upgrade.Cargo, 5, "Carga · 5/5", "Espacios 10 · Peso 90")]
        [TestCase(Upgrade.Oxygen, 1, "Oxígeno · 1/5", "5 → 5,5 min")]
        [TestCase(Upgrade.Oxygen, 5, "Oxígeno · 5/5", "7 min")]
        [TestCase(Upgrade.Fins, 4, "Aletas · 4/5", "3,1 → 3,3 m/s")]
        [TestCase(Upgrade.Armor, 1, "Armadura · 1/5", "Un golpe quita 60 → 54 s")]
        [TestCase(Upgrade.HarpoonWait, 1, "Espera del arpón · 1/5", "8 → 7 s")]
        [TestCase(Upgrade.HarpoonSpeed, 5, "Velocidad del arpón · 5/5", "35 m/s")]
        public void LineShowsTheChange(Upgrade line, int level, string name, string value)
        {
            Assert.AreEqual((name, value, "Máximo"), SuitText.Line(line, level, diver));
        }

        [TestCase(6, "Teclas 1 a 6: usar")]
        [TestCase(9, "Teclas 1 a 9: usar")]
        [TestCase(10, "Teclas 1 a 9 y 0: usar")]
        public void TheKeysFollowTheSlots(int slots, string expected) => Assert.AreEqual(expected, ExpeditionHudText.SlotKeys(slots));

        [Test]
        public void TheTenthSlotIsReadAsItsKey() => Assert.AreEqual("0 · Vacío", ExpeditionHudText.Slot(10, string.Empty));
    }
}
