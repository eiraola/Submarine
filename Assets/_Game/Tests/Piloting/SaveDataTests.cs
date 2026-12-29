using System;
using System.Collections.Generic;
using NUnit.Framework;
using Submarine.Loot;
using Submarine.Player;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    /// <summary>Con las tablas reales de objetos y de niveles.</summary>
    public sealed class SaveDataTests
    {
        const int SmallTank = 1;

        // Tal como lo escribía F04.
        const string F04Json = "{\"Version\":1,\"SavedAtUtc\":639000000000000000,\"Money\":500,\"SpeedLevel\":2,\"Cogs\":3,"
            + "\"Loot\":[{\"Id\":4,\"Stack\":{\"Item\":0,\"Count\":1},\"Position\":{\"x\":10.0,\"y\":-249.65,\"z\":97.0}}],"
            + "\"Players\":[]}";

        static TestCaseData[] InvalidCases() => new[]
        {
            Invalid("otra versión", data => data.Version++),
            Invalid("sin versión", data => data.Version = 0),
            Invalid("fecha negativa", data => data.SavedAtUtc = -1),
            Invalid("fecha imposible", data => data.SavedAtUtc = long.MaxValue),
            Invalid("dinero negativo", data => data.Money = -1),
            Invalid("baúl negativo", data => data.Cogs = -1),
            Invalid("nivel 0", data => data.SpeedLevel = 0),
            Invalid("nivel fuera de la tabla", data => data.SpeedLevel = 3),
            Invalid("profundidad negativa", data => data.DepthLevel = -1),
            Invalid("profundidad fuera de la tabla", data => data.DepthLevel = 3),
            Invalid("estación desconocida", data => data.Stations = 8),
            Invalid("traje fuera de la tabla", data => data.Players[0].Suit = data.Players[0].Suit.With(Upgrade.Fins, 6)),
            Invalid("sin lista de botín", data => data.Loot = null),
            Invalid("botín vacío", data => ChangeLoot(data, new ItemStack(LootSettings.Cog, 0), Vector3.zero)),
            Invalid("botín desconocido", data => ChangeLoot(data, new ItemStack(14, 1), Vector3.zero)),
            Invalid("botín sin sitio", data => ChangeLoot(data, new ItemStack(LootSettings.Cog, 1), new Vector3(0f, float.NaN, 0f))),
            Invalid("sin lista de jugadores", data => data.Players = null),
            Invalid("jugador sin identificador", data => data.Players[0].Id = string.Empty),
            Invalid("jugador repetido", data => data.Players[1].Id = data.Players[0].Id),
            Invalid("jugador sin sitio", data => data.Players[0].Position.x = float.PositiveInfinity),
            Invalid("rotación nula", data => data.Players[0].Rotation = default),
            Invalid("rotación no finita", data => data.Players[0].Rotation.w = float.NaN),
            Invalid("oxígeno negativo", data => data.Players[0].Oxygen = -1f),
            Invalid("oxígeno no finito", data => data.Players[0].Oxygen = float.NaN),
            Invalid("sin inventario", data => data.Players[0].Items = null),
            Invalid("inventario de otro tamaño", data => data.Players[0].Items = new ItemStack[11]),
            Invalid("objeto desconocido", data => data.Players[0].Items[2] = new ItemStack(14, 1))
        };

        LootSettings loot;
        VesselSettings vessel;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            loot = AssetDatabase.LoadAssetAtPath<LootSettings>("Assets/_Game/Settings/LootSettings.asset");
            vessel = AssetDatabase.LoadAssetAtPath<VesselSettings>("Assets/_Game/Settings/VesselSettings.asset");
        }

        [Test]
        public void KeepsEveryFieldThroughJson()
        {
            var original = CreateData();
            var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(original));

            Assert.AreEqual(original.Version, copy.Version);
            Assert.AreEqual(original.SavedAtUtc, copy.SavedAtUtc);
            Assert.AreEqual(original.Money, copy.Money);
            Assert.AreEqual(original.SpeedLevel, copy.SpeedLevel);
            Assert.AreEqual(original.DepthLevel, copy.DepthLevel);
            Assert.AreEqual(original.Stations, copy.Stations);
            Assert.AreEqual(original.Cogs, copy.Cogs);
            CollectionAssert.AreEqual(original.Loot, copy.Loot);
            Assert.AreEqual(original.MapSeed, copy.MapSeed);
            Assert.AreEqual(original.MapCheck, copy.MapCheck);
            CollectionAssert.AreEqual(original.Energy, copy.Energy);
            Assert.AreEqual(original.Players.Count, copy.Players.Count);
            for (var i = 0; i < copy.Players.Count; i++)
            {
                var before = original.Players[i];
                var after = copy.Players[i];
                Assert.AreEqual(before.Id, after.Id);
                Assert.AreEqual(before.Name, after.Name);
                Assert.AreEqual(before.IsAlive, after.IsAlive);
                Assert.AreEqual(before.Position, after.Position);
                Assert.AreEqual(before.Rotation, after.Rotation);
                Assert.AreEqual(before.Oxygen, after.Oxygen);
                CollectionAssert.AreEqual(before.Items, after.Items);
                Assert.AreEqual(before.Suit, after.Suit);
            }

            Assert.IsTrue(copy.IsValid(loot, vessel));
        }

        [Test]
        public void AcceptsAnF04Game()
        {
            var data = JsonUtility.FromJson<SaveData>(F04Json);
            Assert.IsTrue(data.IsValid(loot, vessel));
            Assert.AreEqual(1, data.Loot.Count);
            Assert.IsFalse(HasEnergy(data));
        }

        [Test]
        public void AcceptsAGameFromF05OrF06AndKnowsItHasNoEnergy()
        {
            var data = JsonUtility.FromJson<SaveData>(F04Json.Replace("\"Money\"", "\"HasScrap\":true,\"Money\""));

            Assert.IsTrue(data.IsValid(loot, vessel));
            Assert.IsFalse(HasEnergy(data));
        }

        [Test]
        public void AcceptsAGameFromF07ToF09WithItsEnergyAndKnowsItHasNoMap()
        {
            var data = JsonUtility.FromJson<SaveData>(
                F04Json.Replace("\"Money\"", "\"HasScrap\":true,\"Energy\":[10,4,1],\"Money\""));

            Assert.IsTrue(data.IsValid(loot, vessel));
            CollectionAssert.AreEqual(new[] { 10, 4, 1 }, data.Energy);
            Assert.IsTrue(vessel.IsEnergyValid(data.Energy, data.SpeedLevel));
            Assert.AreEqual(0, data.MapSeed);
            Assert.AreEqual(0, data.MapCheck);
        }

        // Sin traje, estaciones ni profundidad, y con seis espacios.
        [Test]
        public void AcceptsAGameFromBeforeTheSuits()
        {
            var json = JsonUtility.ToJson(CreateData());
            json = System.Text.RegularExpressions.Regex.Replace(json, ",\"(Suit\":\\{[^}]*\\}|DepthLevel\":\\d+|Stations\":\\d+)", string.Empty);
            StringAssert.DoesNotContain("Suit", json);
            StringAssert.DoesNotContain("Stations", json);
            StringAssert.DoesNotContain("DepthLevel", json);
            var data = JsonUtility.FromJson<SaveData>(json);
            System.Array.Resize(ref data.Players[0].Items, 6);

            Assert.IsTrue(data.IsValid(loot, vessel));
            Assert.AreEqual(0, data.DepthLevel);
            Assert.AreEqual(0, data.Stations);
            var player = data.Players[0].ToState();
            Assert.AreEqual(default(SuitLevels), player.Suit);
            Assert.AreEqual(new ItemStack(LootSettings.Cog, 7), player.Items[1]);
            Assert.IsTrue(player.Items[9].IsEmpty);
        }

        [Test]
        public void AllZeroEnergyIsNotAMissingOne()
        {
            var data = CreateData();
            data.Energy = new[] { 0, 0, 0 };
            var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));

            CollectionAssert.AreEqual(new[] { 0, 0, 0 }, copy.Energy);
            Assert.IsTrue(vessel.IsEnergyValid(copy.Energy, copy.SpeedLevel));
        }

        [Test]
        public void ABadEnergyDoesNotSpoilTheGame()
        {
            var data = CreateData();
            data.Energy = new[] { 99, -1 };
            Assert.IsTrue(data.IsValid(loot, vessel));
        }

        [Test]
        public void AcceptsAGameWithNothingLeft()
        {
            var data = CreateData();
            data.Loot.Clear();
            data.Players.Clear();
            Assert.IsTrue(data.IsValid(loot, vessel));
        }

        [TestCaseSource(nameof(InvalidCases))]
        public void Rejects(Action<SaveData> spoil)
        {
            var data = CreateData();
            spoil(data);
            Assert.IsFalse(data.IsValid(loot, vessel));
        }

        [Test]
        public void PlayerComesBackWithEachItemInItsSlot()
        {
            var state = CreateState();
            var copy = SavedPlayer.From("ana", state).ToState();

            Assert.AreEqual(state.Name, copy.Name);
            Assert.AreEqual(state.Life, copy.Life);
            Assert.AreEqual(state.Position, copy.Position);
            Assert.AreEqual(state.Rotation, copy.Rotation);
            Assert.AreEqual(state.Oxygen, copy.Oxygen);
            Assert.AreEqual(state.Suit, copy.Suit);
            Assert.IsTrue(copy.IsFromDisk);
            for (var i = 0; i < Inventory.SlotCount; i++)
            {
                Assert.AreEqual(state.Items[i], copy.Items[i]);
            }
        }

        [Test]
        public void ChangingALoadedPlayerDoesNotTouchTheSavedOne()
        {
            var saved = SavedPlayer.From("ana", CreateState());
            saved.ToState().Items.RemoveAll(LootSettings.Cog);
            Assert.AreEqual(new ItemStack(LootSettings.Cog, 7), saved.Items[1]);
        }

        static bool HasEnergy(SaveData data) => data.Energy != null && data.Energy.Length > 0;

        static TestCaseData Invalid(string name, Action<SaveData> spoil) => new TestCaseData(spoil).SetName($"Rejects: {name}");

        static void ChangeLoot(SaveData data, ItemStack stack, Vector3 position)
        {
            data.Loot[0] = new LootEntry { Id = 1, Stack = stack, Position = position };
        }

        // Con huecos: el espacio 0 está vacío.
        static PlayerState CreateState()
        {
            return new PlayerState
            {
                Name = "Ana Ñ",
                Life = LifeState.Alive,
                Position = new Vector3(1.5f, -20.25f, 3f),
                Rotation = Quaternion.Euler(0f, 90f, 0f),
                Oxygen = 61.5f,
                Items = new Inventory(new[]
                {
                    default, new ItemStack(LootSettings.Cog, 7), default, new ItemStack(SmallTank, 1), default, default,
                    default, default, default, new ItemStack(LootSettings.Cog, 2)
                }),
                Suit = default(SuitLevels).With(Upgrade.Cargo, 5).With(Upgrade.Armor, 3)
            };
        }

        static SaveData CreateData()
        {
            var dead = new PlayerState { Name = "Luis", Life = LifeState.Dead, Rotation = Quaternion.identity };
            return new SaveData
            {
                Version = SaveData.CurrentVersion,
                SavedAtUtc = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc).Ticks,
                Money = 500,
                SpeedLevel = 2,
                DepthLevel = 2,
                Stations = 5,
                Cogs = 3,
                Loot = new List<LootEntry>
                {
                    new LootEntry { Id = 4, Stack = new ItemStack(LootSettings.Cog, 1), Position = new Vector3(10f, -50f, 80f) },
                    new LootEntry { Id = 9, Stack = new ItemStack(SmallTank, 1), Position = new Vector3(12f, -51f, 82f) }
                },
                MapSeed = 123456789,
                MapCheck = -987654321,
                Energy = new[] { 8, 7, 0 },
                Players = new List<SavedPlayer> { SavedPlayer.From("ana", CreateState()), SavedPlayer.From("luis", dead) }
            };
        }
    }
}
