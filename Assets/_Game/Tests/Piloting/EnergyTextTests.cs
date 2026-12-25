using NUnit.Framework;
using Submarine.UI;

namespace Submarine.Piloting.Tests
{
    public sealed class EnergyTextTests
    {
        // Las mitades, hacia arriba.
        [TestCase(0, 0f, "Energía 0/8 · 0 m")]
        [TestCase(1, 31.25f, "Energía 1/8 · 31 m")]
        [TestCase(2, 62.5f, "Energía 2/8 · 63 m")]
        [TestCase(4, 125f, "Energía 4/8 · 125 m")]
        [TestCase(6, 187.5f, "Energía 6/8 · 188 m")]
        [TestCase(8, 250f, "Energía 8/8 · 250 m")]
        public void TheRadarLineSaysUnitsAndRange(int units, float range, string expected)
        {
            Assert.AreEqual(expected, EnergyText.Radar(units, 8, range, 0));
        }

        [TestCase(1, "↑ Energía 6/8 · 188 m")]
        [TestCase(-1, "↓ Energía 6/8 · 188 m")]
        public void TheRadarLineStartsWithTheArrowOfAChange(int change, string expected)
        {
            Assert.AreEqual(expected, EnergyText.Radar(6, 8, 187.5f, change));
        }

        // Las mitades, hacia arriba: 12,5 y 62,5 %.
        [TestCase(0, 8, 0, "0/8 · 0 %")]
        [TestCase(1, 8, 0, "1/8 · 13 %")]
        [TestCase(6, 8, 0, "6/8 · 75 %")]
        [TestCase(3, 4, 0, "3/4 · 75 %")]
        [TestCase(10, 10, 0, "10/10 · 100 %")]
        [TestCase(7, 8, 1, "↑ 7/8 · 88 %")]
        [TestCase(5, 8, -1, "↓ 5/8 · 63 %")]
        public void ARowSaysUnitsAndPercentage(int units, int demand, int change, string expected)
        {
            Assert.AreEqual(expected, EnergyText.Value(units, demand, change));
        }

        // El máximo, como el velocímetro: 37,5 se lee 38.
        [TestCase(1, 6, 8, 37.5f, 0, "Motor: nivel 1 · Energía 6/8 · Máximo 38 km/h")]
        [TestCase(1, 0, 8, 0f, 0, "Motor: nivel 1 · Energía 0/8 · Máximo 0 km/h")]
        [TestCase(2, 10, 10, 70f, 1, "Motor: nivel 2 · Energía 10/10 · Máximo 70 km/h ↑")]
        [TestCase(1, 5, 8, 31.25f, -1, "Motor: nivel 1 · Energía 5/8 · Máximo 32 km/h ↓")]
        public void ThePilotLineSaysUnitsAndMaxSpeed(int level, int units, int demand, float maxKmh, int change,
            string expected)
        {
            Assert.AreEqual(expected, EnergyText.Pilot(level, units, demand, maxKmh, change));
        }

        [TestCase(EnergySystem.Movement, "Movimiento", EnergyResult.AtMaximum, "Movimiento ya está al 100 %")]
        [TestCase(EnergySystem.Movement, "Movimiento", EnergyResult.AtZero, "Movimiento ya está a 0")]
        [TestCase(EnergySystem.Shields, "Escudos", EnergyResult.AtMaximum, "Escudos ya están al 100 %")]
        [TestCase(EnergySystem.Shields, "Escudos", EnergyResult.AtZero, "Escudos ya están a 0")]
        [TestCase(EnergySystem.Radar, "Radar", EnergyResult.NoFreeEnergy, "No queda energía libre: quita de otro sistema")]
        [TestCase(EnergySystem.Radar, "Radar", EnergyResult.Done, "")]
        public void ARejectionExplainsTheReason(EnergySystem system, string systemName, EnergyResult result,
            string expected)
        {
            Assert.AreEqual(expected, EnergyText.Rejected(system, systemName, result));
        }

        [TestCase(0, 15, 0, "Energía libre: 0 de 15")]
        [TestCase(0, 9, 0, "Energía libre: 0 de 9")]
        [TestCase(6, 15, 1, "Energía libre: 6 de 15 ↑")]
        [TestCase(0, 9, -1, "Energía libre: 0 de 9 ↓")]
        public void ThePanelSaysTheFreeEnergy(int free, int available, int change, string expected)
        {
            Assert.AreEqual(expected, EnergyText.Free(free, available, change));
        }

        // Las mitades, hacia arriba: 12,5 y 37,5 %.
        [TestCase(0, "Sin energía: no reducen los golpes")]
        [TestCase(1, "Los golpes quitan un 13 % menos")]
        [TestCase(2, "Los golpes quitan un 25 % menos")]
        [TestCase(3, "Los golpes quitan un 38 % menos")]
        [TestCase(4, "Los golpes quitan un 50 % menos")]
        public void TheShieldsNoteSaysTheReduction(int units, string expected)
        {
            Assert.AreEqual(expected, EnergyText.Shields(units, 4, 0.5f));
        }
    }
}
