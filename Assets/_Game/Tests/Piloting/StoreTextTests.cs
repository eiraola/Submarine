using System;
using NUnit.Framework;
using Submarine.Player;
using Submarine.UI;

namespace Submarine.Piloting.Tests
{
    public sealed class StoreTextTests
    {
        [TestCase(0, 0, "Baúl: vacío")]
        [TestCase(1, 100, "Baúl: 1 rueda · Valor: 100")]
        [TestCase(12, 1200, "Baúl: 12 ruedas · Valor: 1200")]
        public void CargoCountsTheCogs(int cogs, int value, string expected)
        {
            Assert.AreEqual(expected, StoreText.Cargo(cogs, value));
        }

        [TestCase(1, "Llevas 1 rueda: déjala en el baúl para venderla")]
        [TestCase(10, "Llevas 10 ruedas: déjalas en el baúl para venderlas")]
        public void CarriedExplainsWhereToLeaveThem(int cogs, string expected)
        {
            Assert.AreEqual(expected, StoreText.Carried(cogs));
        }

        [Test]
        public void UpgradeShowsTheChangeAndThePrice()
        {
            Assert.AreEqual("Dinero: 1500", StoreText.Money(1500));
            Assert.AreEqual("Velocidad: nivel 2 · 50 → 70 km/h al 100 % de energía · Precio: 1000",
                StoreText.Upgrade(2, 50f, 70f, 1000));
            Assert.AreEqual("Velocidad: nivel 2 · 70 km/h al 100 % de energía · Máximo disponible", StoreText.MaxUpgrade(2, 70f));
            Assert.AreEqual("Faltan 300", StoreText.Missing(300));
        }

        [TestCase(StoreAnswer.Done, "")]
        [TestCase(StoreAnswer.TrunkEmpty, "El baúl está vacío")]
        [TestCase(StoreAnswer.AlreadyBought, "Ya está comprado")]
        [TestCase(StoreAnswer.Closed, "La tienda está cerrada")]
        public void RefusalExplainsTheReason(StoreAnswer answer, string expected)
        {
            Assert.AreEqual(expected, StoreText.Refusal(answer));
        }

        [TestCase(CrewNoticeKind.Sold, 10, 1000, "Ana ha vendido 10 ruedas por 1000")]
        [TestCase(CrewNoticeKind.Sold, 1, 100, "Ana ha vendido 1 rueda por 100")]
        [TestCase(CrewNoticeKind.Bought, 0, 1000, "Ana ha comprado Velocidad, nivel 2")]
        [TestCase(CrewNoticeKind.CogsInTrunk, 5, 0, "Las ruedas de Ana están en el baúl")]
        [TestCase(CrewNoticeKind.CogsInWater, 5, 0, "Las ruedas de Ana han quedado en el agua")]
        [TestCase(CrewNoticeKind.SaveFailed, 0, 0, "No se ha podido guardar")]
        [TestCase(CrewNoticeKind.MapChanged, 0, 0, "El Foso ha cambiado. Conserváis el dinero, la mejora y la carga")]
        public void NoticeNamesThePlayer(CrewNoticeKind kind, int cogs, int amount, string expected)
        {
            var notice = new CrewNotice { Kind = kind, PlayerName = "Ana", Cogs = cogs, Amount = amount, SpeedLevel = 2 };
            Assert.AreEqual(expected, StoreText.Notice(notice));
        }

        [Test]
        public void DeathNoticesNameTheDead()
        {
            var died = new CrewNotice { Kind = CrewNoticeKind.Died, PlayerName = "Ana", Depth = 250.7f };
            Assert.AreEqual("Ana ha muerto a 250 m de profundidad", StoreText.Notice(died));

            var lost = new CrewNotice { Kind = CrewNoticeKind.BodyLost, PlayerName = "Ana" };
            Assert.AreEqual("No se ha llegado a tiempo: Ana volverá en el muelle", StoreText.Notice(lost));

            var revived = new CrewNotice { Kind = CrewNoticeKind.Revived, PlayerName = "Beto", OtherName = "Ana" };
            Assert.AreEqual("Beto ha reanimado a Ana", StoreText.Notice(revived));
        }

        [Test]
        public void SavedShowsTheDateTheMoneyAndTheLevel()
        {
            Assert.AreEqual("Guardada: 23/12/2026, 18:40 · Dinero: 500 · Velocidad: nivel 2",
                StoreText.Saved(new DateTime(2026, 12, 23, 18, 40, 59), 500, 2));
        }
    }
}
