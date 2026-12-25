using Submarine.Piloting;
using UnityEngine;

namespace Submarine.UI
{
    public enum RadarStatus
    {
        Sweeping,
        Recharging,
        NoOperator,
        NoEnergy,
        Ready
    }

    /// <summary>Textos y posiciones de la pantalla del radar, según Docs/UI.md.</summary>
    public static class RadarScreenText
    {
        /// <summary>El primero que se cumpla, en el orden de <see cref="RadarStatus"/>.</summary>
        /// <param name="elapsed">Segundos desde que empezó el último barrido.</param>
        public static RadarStatus StatusOf(double elapsed, bool hasOperator, bool hasEnergy, RadarSettings settings)
        {
            return elapsed < settings.SweepTime ? RadarStatus.Sweeping
                : elapsed < settings.SweepTime + settings.RechargeTime ? RadarStatus.Recharging
                : !hasOperator ? RadarStatus.NoOperator
                : !hasEnergy ? RadarStatus.NoEnergy
                : RadarStatus.Ready;
        }

        public static string Status(RadarStatus status)
        {
            switch (status)
            {
                case RadarStatus.Sweeping: return "Barriendo";
                case RadarStatus.Recharging: return "Recargando";
                case RadarStatus.NoOperator: return "Sin operador";
                case RadarStatus.NoEnergy: return "Sin energía";
                default: return "Listo";
            }
        }

        public static string RangeLegend(float metersPerLine) => $"Líneas: cada {metersPerLine:0.#} m";

        public static string HeightLegend(float metersPerUnit) => $"Altura: cada 1 son {metersPerUnit:0.#} m";

        /// <summary>Siempre con signo. El cero, «+0».</summary>
        public static string Height(int value) => value < 0 ? $"{value}" : $"+{value}";

        /// <summary>Píxeles desde el centro del mapa, con la proa arriba: X a la derecha e Y hacia abajo.</summary>
        /// <param name="offset">Metros en el espacio del casco: X a estribor e Y a proa.</param>
        public static Vector2 MapPosition(Vector2 offset, float pixelsPerMeter)
        {
            return new Vector2(offset.x, -offset.y) * pixelsPerMeter;
        }
    }
}
