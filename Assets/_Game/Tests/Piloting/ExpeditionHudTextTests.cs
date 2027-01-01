using NUnit.Framework;
using Submarine.Loot;
using Submarine.Player;
using Submarine.UI;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    public sealed class ExpeditionHudTextTests
    {
        [TestCase(300f, OxygenLevel.Normal)]
        [TestCase(100.1f, OxygenLevel.Normal)]
        [TestCase(100f, OxygenLevel.Low)]
        [TestCase(30.1f, OxygenLevel.Low)]
        [TestCase(30f, OxygenLevel.Critical)]
        [TestCase(0f, OxygenLevel.Critical)]
        public void LevelChangesAtItsLimit(float seconds, OxygenLevel expected)
        {
            Assert.AreEqual(expected, ExpeditionHudText.Level(seconds, 100f, 30f));
        }

        [TestCase(0f, 0)]
        [TestCase(0.01f, 1)]
        [TestCase(33.3333f, 34)]
        [TestCase(80f, 80)]
        [TestCase(80.00001f, 80)]
        public void OxygenRoundsUp(float value, int expected)
        {
            Assert.AreEqual(expected, ExpeditionHudText.RoundUp(value));
        }

        [TestCase(40f, 0f, 1500f, 0f, true, TestName = "Entrar en una base")]
        [TestCase(1500f, 0f, 40f, 0f, true, TestName = "Salir de una base")]
        [TestCase(1500f, 0f, 1500f, 5f, false, TestName = "De un observado a otro, dentro de las bases")]
        [TestCase(40f, 0f, 40f, 200f, false, TestName = "Un salto fuera de las bases")]
        public void FadesWhenTheViewCrossesABaseDoor(float fromX, float fromZ, float toX, float toZ, bool expected)
        {
            Assert.AreEqual(expected, ExpeditionHud.NeedsBaseFade(new Vector3(fromX, -300f, fromZ), new Vector3(toX, -300f, toZ)));
        }

        [Test]
        public void OxygenNamesItsLevel()
        {
            Assert.AreEqual("Oxígeno: 80 %", ExpeditionHudText.Oxygen(OxygenLevel.Normal, 80));
            Assert.AreEqual("Oxígeno bajo: 34 %", ExpeditionHudText.Oxygen(OxygenLevel.Low, 34));
            Assert.AreEqual("Oxígeno crítico: 10 %", ExpeditionHudText.Oxygen(OxygenLevel.Critical, 10));
            Assert.AreEqual("Oxígeno bajo: 100 s. Vuelve o usa una bombona.",
                ExpeditionHudText.OxygenWarning(OxygenLevel.Low, 100));
            Assert.AreEqual("¡Sin apenas oxígeno! 27 s", ExpeditionHudText.OxygenWarning(OxygenLevel.Critical, 27));
        }

        [Test]
        public void InventoryWritesTheCountOnlyAboveOne()
        {
            Assert.AreEqual("1 · Rueda dentada ×10", ExpeditionHudText.Slot(1, ExpeditionHudText.Item("Rueda dentada", 10)));
            Assert.AreEqual("2 · Bombona grande", ExpeditionHudText.Slot(2, ExpeditionHudText.Item("Bombona grande", 1)));
            Assert.AreEqual("3 · Vacío", ExpeditionHudText.Slot(3, string.Empty));
            Assert.AreEqual("Peso: 23 de 50", ExpeditionHudText.Weight(23, 50));
        }

        [Test]
        public void PromptsChangeWhileHolding()
        {
            Assert.AreEqual("Mantén E: recoger Rueda dentada", ExpeditionHudText.PickUp("Rueda dentada", false));
            Assert.AreEqual("Recogiendo Rueda dentada", ExpeditionHudText.PickUp("Rueda dentada", true));
            Assert.AreEqual("Mantén E: guardar botín · Baúl: 5 de 20", ExpeditionHudText.Deposit(5, 20, false));
            Assert.AreEqual("Guardando botín · Baúl: 6 de 20", ExpeditionHudText.Deposit(6, 20, true));
            Assert.AreEqual("Baúl: 5 de 20", ExpeditionHudText.Trunk(5, 20));
        }

        [TestCase(ActionNotice.NoSlots, "No te quedan espacios")]
        [TestCase(ActionNotice.TooHeavy, "Pesa demasiado: llevas 45 de 50")]
        [TestCase(ActionNotice.AlreadyTaken, "Ya lo han recogido")]
        [TestCase(ActionNotice.OxygenFull, "Oxígeno lleno")]
        [TestCase(ActionNotice.TrunkFull, "Baúl lleno")]
        [TestCase(ActionNotice.OnlyCargo, "Aquí solo se guarda botín")]
        [TestCase(ActionNotice.ExitBlocked, "Salida bloqueada")]
        public void NoticeExplainsTheReason(ActionNotice notice, string expected)
        {
            Assert.AreEqual(expected, ExpeditionHudText.Notice(notice, 45, 50, 10));
        }

        [TestCase(LifeState.Dead, true, "Volverás cuando el submarino llegue al muelle")]
        [TestCase(LifeState.Dead, false, "Volverás al muelle en unos segundos")]
        [TestCase(LifeState.Waiting, true, "Entrarás cuando el submarino llegue al muelle")]
        public void WatchingExplainsWhenToReturn(LifeState life, bool isDiveActive, string expected)
        {
            Assert.AreEqual(expected, ExpeditionHudText.WatchingHint(life, isDiveActive));
        }

        [TestCase("Ana", "Esperando a Ana: 45 s", "Si no vuelve, la partida termina")]
        [TestCase("Ana y Beto", "Esperando a Ana y Beto: 45 s", "Si nadie vuelve, la partida termina")]
        public void AwaitingCountsDown(string names, string title, string hint)
        {
            Assert.AreEqual(title, ExpeditionHudText.Awaiting(names, 45));
            Assert.AreEqual(hint, ExpeditionHudText.AwaitingHint(names));
        }

        [Test]
        public void EndNamesTheLastDeathAndTheCogs()
        {
            Assert.AreEqual("Último en morir: Ana, a 250 m de profundidad", ExpeditionHudText.LastDeath("Ana", 250.7f));
            Assert.AreEqual("Ruedas en el baúl: 12", ExpeditionHudText.FinalCogs(12));
        }

        [TestCase("Ana", 250.7f, "El submarino ha sido destruido a 250 m. Pilotaba Ana")]
        [TestCase("", 250.7f, "El submarino ha sido destruido a 250 m. No pilotaba nadie")]
        [TestCase("Ana", 0f, "El submarino ha sido destruido en la superficie. Pilotaba Ana")]
        public void EndTellsTheDestruction(string pilot, float depth, string expected)
        {
            Assert.AreEqual(expected, ExpeditionHudText.Destroyed(pilot, depth));
        }

        [Test]
        public void BodyPromptsNameTheDead()
        {
            Assert.AreEqual("Mantén E: llevar a Ana", ExpeditionHudText.CarryBody("Ana", false, false));
            Assert.AreEqual("Mantén E: llevar a Ana. Se te caerá parte de la carga",
                ExpeditionHudText.CarryBody("Ana", true, false));
            Assert.AreEqual("Recogiendo a Ana", ExpeditionHudText.CarryBody("Ana", true, true));
            Assert.AreEqual("Mantén E: dejar a Ana", ExpeditionHudText.PutDownBody("Ana", false));
            Assert.AreEqual("Dejando a Ana", ExpeditionHudText.PutDownBody("Ana", true));
            Assert.AreEqual("Ya llevas a Beto", ExpeditionHudText.AlreadyCarrying("Beto"));
            Assert.AreEqual("Llevas a Ana: 38", ExpeditionHudText.BodyWeight("Ana", 38));
            Assert.AreEqual("Mantén E: reanimar a Ana", ExpeditionHudText.Revive("Ana", false));
            Assert.AreEqual("Reanimando a Ana", ExpeditionHudText.Revive("Ana", true));
            Assert.AreEqual("Desfibrilador en uso", DiveHudText.Prompt(Interaction.DefibrillatorInUse));
        }

        [TestCase(600, "10:00")]
        [TestCase(452, "7:32")]
        [TestCase(42, "0:42")]
        [TestCase(5, "0:05")]
        public void RescueTimeIsInMinutes(int seconds, string expected)
        {
            Assert.AreEqual(expected, ExpeditionHudText.RescueTime(seconds));
        }

        [Test]
        public void RescueLineNamesTheDead()
        {
            Assert.AreEqual("Ana", ExpeditionHudText.RescueName("Ana", false));
            Assert.AreEqual("Ana:", ExpeditionHudText.RescueName("Ana", true));
        }

        [Test]
        public void RescueHintSaysWhoCarriesTheDead()
        {
            Assert.AreEqual("Te lleva Beto · 7:32", ExpeditionHudText.RescueHint("Beto", 452));
            Assert.AreEqual("Tiempo para rescatarte: 7:32", ExpeditionHudText.RescueHint(string.Empty, 452));
        }

        // Los nombres dependen del orden de la tabla real.
        [Test]
        public void CargoDroppedNamesEachKind()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LootSettings>("Assets/_Game/Settings/LootSettings.asset");
            Assert.AreEqual("Bombona pequeña", settings.Items[1].Name);
            Assert.AreEqual("Bombona mediana", settings.Items[2].Name);
            Assert.AreEqual("Bombona grande", settings.Items[3].Name);
            Assert.AreEqual($"Tesoro (vale {settings.Items[LootSettings.Treasure].Cogs} ruedas)", settings.Items[LootSettings.Treasure].Name);

            Assert.AreEqual("Se te ha caído: 1 rueda", ExpeditionHudText.CargoDropped(Dropped((0, 1))));
            Assert.AreEqual("Se te han caído: 8 ruedas, 1 bombona grande",
                ExpeditionHudText.CargoDropped(Dropped((3, 1), (0, 5), (0, 3))));
            Assert.AreEqual("Se te han caído: 1 bombona mediana, 2 bombonas pequeñas",
                ExpeditionHudText.CargoDropped(Dropped((1, 1), (2, 1), (1, 1))));
            Assert.AreEqual("Se te ha caído: 1 tesoro", ExpeditionHudText.CargoDropped(Dropped((4, 1))));
            Assert.AreEqual("Se te han caído: 2 atunes, 1 alga, 3 conchas",
                ExpeditionHudText.CargoDropped(Dropped((5, 2), (LootSettings.Seaweed, 1), (LootSettings.Shell, 3))));
            Assert.AreEqual("Se te han caído: 1 cebo de 30 s, 1 cebo de 75 s, 1 cebo de 3 min",
                ExpeditionHudText.CargoDropped(Dropped((8, 1), (9, 1), (10, 1))));
            Assert.AreEqual("Se te han caído: 1 plato de resistencia, 2 platos de nado de 30 s, 1 plato de nado de 90 s",
                ExpeditionHudText.CargoDropped(Dropped((11, 1), (12, 2), (13, 1))));
            Assert.AreEqual("Se te han caído: 1 tesoro, 3 ruedas", ExpeditionHudText.CargoDropped(Dropped((0, 3), (4, 1))));
            for (var i = 14; i < settings.Items.Count; i++)
            {
                Assert.AreEqual($"Se te ha caído: 1 {settings.Items[i].Name.ToLowerInvariant()}", ExpeditionHudText.CargoDropped(Dropped((i, 1))));
            }
        }

        [Test]
        public void TheTreasureTellsWhatItIsWorthAndWhatItNeeds()
        {
            Assert.AreEqual("El tesoro necesita 10 de espacio en el baúl",
                ExpeditionHudText.Notice(ActionNotice.TreasureNeedsRoom, 20, 50, 10));
            Assert.AreEqual("Tesoro guardado: +10 ruedas", ExpeditionHudText.Notice(ActionNotice.TreasureStored, 20, 50, 10));
        }

        static Inventory Dropped(params (int item, int count)[] stacks)
        {
            var slots = new ItemStack[Inventory.SlotCount];
            for (var i = 0; i < stacks.Length; i++)
            {
                slots[i] = new ItemStack(stacks[i].item, stacks[i].count);
            }

            return new Inventory(slots);
        }
    }
}
