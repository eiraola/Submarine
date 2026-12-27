using NUnit.Framework;
using Submarine.Player;
using Submarine.UI;

namespace Submarine.Piloting.Tests
{
    public sealed class DiveHudTextTests
    {
        [TestCase(0f, "Submarino en la superficie")]
        [TestCase(0.01f, "Profundidad del submarino: 1 m")]
        [TestCase(123.9f, "Profundidad del submarino: 123 m")]
        public void DepthRoundsDownWithOneMeterAsMinimum(float depth, string expected)
        {
            Assert.AreEqual(expected, DiveHudText.Depth(DiveHudText.RoundDepth(depth)));
        }

        [TestCase(0f, "Parado")]
        [TestCase(0.001f, "Adelante 1 km/h")]
        [TestCase(-0.001f, "Atrás 1 km/h")]
        [TestCase(11.2f, "Adelante 12 km/h")]
        [TestCase(50f / 3.6f * 3.6f, "Adelante 50 km/h")]
        public void SpeedOnlyReadsStoppedAtExactZero(float kmh, string expected)
        {
            Assert.AreEqual(expected, DiveHudText.Speed(DiveHudText.RoundSpeed(kmh)));
        }

        [TestCase(0f, "Recto")]
        [TestCase(-20f, "Izquierda 20 °/s")]
        [TestCase(0.2f, "Derecha 1 °/s")]
        [TestCase(1.01f, "Derecha 2 °/s")]
        public void TurnShowsItsSide(float degrees, string expected)
        {
            Assert.AreEqual(expected, DiveHudText.Turn(DiveHudText.RoundSpeed(degrees)));
        }

        [TestCase(0f, "Estable")]
        [TestCase(2.5f, "Subiendo 2,5 m/s")]
        [TestCase(-3f, "Bajando 3,0 m/s")]
        [TestCase(-0.02f, "Bajando 0,1 m/s")]
        public void VerticalShowsTenths(float metersPerSecond, string expected)
        {
            Assert.AreEqual(expected, DiveHudText.Vertical(DiveHudText.RoundSpeed(metersPerSecond * 10f)));
        }

        [TestCase(Interaction.Sit, "E: sentarse a pilotar")]
        [TestCase(Interaction.SitAtRadar, "E: sentarse al radar")]
        [TestCase(Interaction.ExitToWater, "E: salir al agua")]
        [TestCase(Interaction.EnterFromWater, "E: entrar en el submarino")]
        [TestCase(Interaction.ClimbLadder, "E: subir al muelle")]
        [TestCase(Interaction.DescendLadder, "E: bajar al agua")]
        [TestCase(Interaction.OpenStore, "E: abrir la tienda")]
        [TestCase(Interaction.StoreClosed, "La tienda abre cuando el submarino llegue al muelle")]
        public void PromptNamesWhatIsAimed(Interaction interaction, string expected)
        {
            Assert.AreEqual(expected, DiveHudText.Prompt(interaction));
        }

        [Test]
        public void ThePilotNearTheDockSeesBothKeys()
        {
            Assert.AreEqual("F: embarcar · E: levantarse", DiveHudText.PilotDock);
        }

        [Test]
        public void ATakenSeatNamesItsOccupant()
        {
            Assert.AreEqual("Asiento ocupado por Ana", DiveHudText.SeatTaken("Ana"));
        }
    }
}
