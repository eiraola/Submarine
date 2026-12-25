using Submarine.Piloting;
using UnityEngine;

namespace Submarine.UI
{
    /// <summary>Textos de la energía, según Docs/UI.md.</summary>
    public static class EnergyText
    {
        /// <summary>Los clics del panel.</summary>
        public const string Hint = "Clic izquierdo: +1 · Clic derecho: −1";

        /// <param name="available">La que se puede repartir ahora: las averías la bajan.</param>
        /// <param name="change">1 si la disponible acaba de subir, -1 si acaba de bajar y 0 si no.</param>
        public static string Free(int free, int available, int change)
        {
            return $"Energía libre: {free} de {available}{EndArrow(change)}";
        }

        /// <summary>La nota de los escudos.</summary>
        /// <param name="reduction">Parte del daño que quitan con toda su energía, de 0 a 1.</param>
        public static string Shields(int units, int demand, float reduction)
        {
            return units == 0
                ? "Sin energía: no reducen los golpes"
                : $"Los golpes quitan un {Round(100f * reduction * units / demand)} % menos";
        }

        /// <summary>El valor de una fila del panel.</summary>
        /// <param name="change">1 si acaba de subir, -1 si acaba de bajar y 0 si no.</param>
        public static string Value(int units, int demand, int change)
        {
            return $"{Arrow(change)}{units}/{demand} · {Round(100f * units / demand)} %";
        }

        /// <summary>La línea de la pantalla del radar.</summary>
        /// <param name="range">Metros. Alcance horizontal con esas unidades.</param>
        /// <param name="change">1 si acaba de subir, -1 si acaba de bajar y 0 si no.</param>
        public static string Radar(int units, int demand, float range, int change)
        {
            return $"{Arrow(change)}Energía {units}/{demand} · {Round(range)} m";
        }

        /// <summary>La línea del piloto.</summary>
        /// <param name="maxKmh">Velocidad máxima con esas unidades. Se redondea como el velocímetro.</param>
        /// <param name="change">1 si acaba de subir, -1 si acaba de bajar y 0 si no.</param>
        public static string Pilot(int level, int units, int demand, float maxKmh, int change)
        {
            return $"Motor: nivel {level} · Energía {units}/{demand} · Máximo {DiveHudText.RoundSpeed(maxKmh)} km/h{EndArrow(change)}";
        }

        /// <summary>Por qué no se ha hecho un cambio.</summary>
        /// <returns>Vacío si se ha hecho.</returns>
        public static string Rejected(EnergySystem system, string systemName, EnergyResult result)
        {
            var verb = system == EnergySystem.Shields ? "están" : "está";
            switch (result)
            {
                case EnergyResult.AtMaximum: return $"{systemName} ya {verb} al 100 %";
                case EnergyResult.NoFreeEnergy: return "No queda energía libre: quita de otro sistema";
                case EnergyResult.AtZero: return $"{systemName} ya {verb} a 0";
                default: return string.Empty;
            }
        }

        static string Arrow(int change) => change > 0 ? "↑ " : change < 0 ? "↓ " : string.Empty;

        static string EndArrow(int change) => change > 0 ? " ↑" : change < 0 ? " ↓" : string.Empty;

        // Mathf.RoundToInt llevaría las mitades al par: 62,5 daría 62.
        static int Round(float value) => Mathf.FloorToInt(value + 0.5f);
    }
}
