using NUnit.Framework;
using Submarine.Player;
using Submarine.UI;

namespace Submarine.Piloting.Tests
{
    public sealed class RepairTextTests
    {
        [TestCase(100f, false, "Casco 100/100")]
        [TestCase(73.1f, false, "Casco 74/100")]
        [TestCase(25f, true, "Casco crítico 25/100")]
        [TestCase(0.2f, true, "Casco crítico 1/100")]
        [TestCase(0f, true, "Casco crítico 0/100")]
        public void HullRoundsUp(float life, bool isCritical, string expected)
        {
            Assert.AreEqual(expected, RepairText.Hull(ExpeditionHudText.RoundUp(life), 100, isCritical));
        }

        [Test]
        public void LostLifeHasItsSign() => Assert.AreEqual("−18", RepairText.Lost(18));

        // El mínimo actúa si suman más de 12.
        [TestCase(new int[0], "Sin averías")]
        [TestCase(new[] { 6 }, "Avería: −6")]
        [TestCase(new[] { 6, 2 }, "Averías: −6 −2 = −8")]
        [TestCase(new[] { 6, 6 }, "Averías: −6 −6 = −12")]
        [TestCase(new[] { 6, 6, 2 }, "Averías: −6 −6 −2 = −14 · Siempre quedan 3")]
        [TestCase(new[] { 6, 6, 6 }, "Averías: −6 −6 −6 = −18 · Siempre quedan 3")]
        public void FaultsShowTheirSum(int[] losses, string expected)
        {
            Assert.AreEqual(expected, RepairText.Faults(losses, 15, 3));
        }

        [TestCase(1, 2, "Fuga de agua en máquinas: −2 de energía")]
        [TestCase(2, 4, "Abolladura en máquinas: −4 de energía")]
        [TestCase(3, 6, "Incendio en máquinas: −6 de energía")]
        public void ANewFaultIsNamedByItsFirstStep(int level, int energy, string expected)
        {
            var notice = new CrewNotice { Kind = CrewNoticeKind.Fault, FaultLevel = level, Amount = energy };
            Assert.AreEqual(expected, StoreText.Notice(notice));
        }

        [TestCase(Tool.Extinguisher, "extintor")]
        [TestCase(Tool.Hammer, "martillo")]
        [TestCase(Tool.Welder, "soldador")]
        public void EveryToolTextNamesIt(Tool tool, string name)
        {
            Assert.AreEqual($"E: coger el {name}", RepairText.TakeTool(tool));
            Assert.AreEqual($"E: dejar el {name}", RepairText.ReturnTool(tool));
            Assert.AreEqual($"En la mano: {name}", RepairText.InHand(tool));
            Assert.AreEqual($"El {name} ha vuelto a su sitio", RepairText.ToolTimedOut(tool));
        }

        [Test]
        public void SwappingNamesFirstTheToolInHand()
        {
            Assert.AreEqual("E: cambiar el martillo por el soldador", RepairText.SwapTool(Tool.Hammer, Tool.Welder));
        }

        [Test]
        public void AnEmptySlotTellsWhoHasTheTool() => Assert.AreEqual("Lo tiene Ana", RepairText.ToolTaken("Ana"));

        [TestCase(3, FaultStep.Fire, Tool.Extinguisher, false, "Mantén clic izquierdo: apagar · Paso 1 de 3")]
        [TestCase(3, FaultStep.Fire, Tool.Extinguisher, true, "Apagando el fuego · Paso 1 de 3")]
        [TestCase(3, FaultStep.Fire, Tool.Welder, false, "Primero apaga el fuego: extintor · Paso 1 de 3")]
        [TestCase(3, FaultStep.Fire, null, false, "Primero apaga el fuego: extintor · Paso 1 de 3")]
        [TestCase(3, FaultStep.Dent, Tool.Hammer, false, "Clic izquierdo: golpear · 2 de 5 golpes · Paso 2 de 3")]
        [TestCase(2, FaultStep.Dent, Tool.Hammer, false, "Clic izquierdo: golpear · 2 de 5 golpes · Paso 1 de 2")]
        [TestCase(3, FaultStep.Dent, Tool.Extinguisher, false, "Primero endereza la abolladura: martillo · Paso 2 de 3")]
        [TestCase(3, FaultStep.Leak, Tool.Welder, false, "Mantén clic izquierdo: soldar · Paso 3 de 3")]
        [TestCase(1, FaultStep.Leak, Tool.Welder, true, "Soldando la fuga · Paso 1 de 1")]
        [TestCase(2, FaultStep.Leak, Tool.Hammer, false, "Suelda la fuga: soldador · Paso 2 de 2")]
        public void ARepairTellsWhatToDoAndItsStep(int level, FaultStep step, Tool? held, bool isUsing, string expected)
        {
            var fault = new Fault { Level = (byte)level, Step = step };
            Assert.AreEqual(expected, RepairText.Repair(fault, held, isUsing, 2, 5));
        }

        // Cada paso se repara con la herramienta de su misma posición.
        [Test]
        public void ToolsFollowTheOrderOfTheSteps()
        {
            Assert.AreEqual((int)FaultStep.Fire, (int)Tool.Extinguisher);
            Assert.AreEqual((int)FaultStep.Dent, (int)Tool.Hammer);
            Assert.AreEqual((int)FaultStep.Leak, (int)Tool.Welder);
        }

        [Test]
        public void ToolStatesDifferByAnyField()
        {
            var state = new ToolState { HolderId = 1 };
            Assert.IsTrue(state.Equals(new ToolState { HolderId = 1 }));
            Assert.IsFalse(state.Equals(new ToolState { HolderId = 2 }));
            Assert.IsFalse(state.Equals(new ToolState { HolderId = 1, IsUsing = true }));

            // El 0 es el anfitrión: el valor por defecto no es «libre».
            Assert.IsFalse(default(ToolState).Equals(ToolState.Free));
        }
    }
}
