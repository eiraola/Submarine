using Submarine.Player;
using UnityEngine;

namespace Submarine.UI
{
    /// <summary>Textos y redondeos de la capa de inmersión, según Docs/UI.md.</summary>
    public static class DiveHudText
    {
        /// <summary>Para quien pilota cerca del muelle.</summary>
        public const string PilotDock = "F: embarcar · E: levantarse";

        // Evita que 50,00001 se lea como 51.
        const float RoundingTolerance = 0.001f;

        /// <summary>Metros enteros hacia abajo. Sumergido, 1 como mínimo.</summary>
        public static int RoundDepth(float depth) => depth <= 0f ? 0 : Mathf.Max(1, Mathf.FloorToInt(depth));

        /// <summary>Se aleja del cero: solo da 0 con el valor en cero exacto. Conserva el signo.</summary>
        public static int RoundSpeed(float speed)
        {
            if (speed == 0f)
            {
                return 0;
            }

            var magnitude = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(speed) - RoundingTolerance));
            return speed > 0f ? magnitude : -magnitude;
        }

        public static string Depth(int meters)
        {
            return meters == 0 ? "Submarino en la superficie" : $"Profundidad del submarino: {meters} m";
        }

        /// <summary>Cerca de su límite.</summary>
        public static string DepthNearLimit(int meters, float limit) => $"Submarino: {meters} m · Límite: {limit:0} m";

        public static string Speed(int kmh)
        {
            return kmh == 0 ? "Parado" : $"{(kmh > 0 ? "Adelante" : "Atrás")} {Mathf.Abs(kmh)} km/h";
        }

        public static string Turn(int degrees)
        {
            return degrees == 0 ? "Recto" : $"{(degrees > 0 ? "Derecha" : "Izquierda")} {Mathf.Abs(degrees)} °/s";
        }

        /// <param name="tenths">Décimas de m/s. Positivas al subir.</param>
        public static string Vertical(int tenths)
        {
            var magnitude = Mathf.Abs(tenths);
            return tenths == 0 ? "Estable" : $"{(tenths > 0 ? "Subiendo" : "Bajando")} {magnitude / 10},{magnitude % 10} m/s";
        }

        /// <returns>Vacío si no hay nada que mostrar.</returns>
        public static string Prompt(Interaction interaction)
        {
            switch (interaction)
            {
                case Interaction.Board: return "E: embarcar";
                case Interaction.Disembark: return "E: desembarcar";
                case Interaction.NoSpace: return "No hay espacio en el muelle para desembarcar.";
                case Interaction.ExitToWater: return "E: salir al agua";
                case Interaction.EnterFromWater: return "E: entrar en el submarino";
                case Interaction.EnterBase: return "E: entrar en la base";
                case Interaction.LeaveBase: return "E: salir de la base";
                case Interaction.ClimbLadder: return "E: subir al muelle";
                case Interaction.DescendLadder: return "E: bajar al agua";
                case Interaction.Sit: return "E: sentarse a pilotar";
                case Interaction.SitAtRadar: return "E: sentarse al radar";
                case Interaction.StandUp: return "E: levantarse";
                case Interaction.OpenStore: return "E: abrir la tienda";
                case Interaction.StoreClosed: return "La tienda abre cuando el submarino llegue al muelle";
                case Interaction.OpenSuits: return "E: mejorar el traje";
                case Interaction.SuitsClosed: return SuitText.Closed;
                case Interaction.OpenKitchen: return "E: cocinar";
                case Interaction.UsePeriscope: return "Clic izquierdo: mirar por el periscopio";
                case Interaction.DefibrillatorInUse: return "Desfibrilador en uso";
                default: return string.Empty;
            }
        }

        public static string SeatTaken(string occupantName) => $"Asiento ocupado por {occupantName}";

        public static string PeriscopeTaken(string occupantName) => $"Lo está usando {occupantName}";

        public static string PeriscopeView(bool isBelow) => isBelow ? "Vista inferior" : "Vista superior";

        public static string PeriscopeKeys(bool isBelow)
        {
            return $"F: ver por {(isBelow ? "encima" : "debajo")} · Ratón: girar · E o clic derecho: salir";
        }

        public static string Notice(DiveNotice notice)
        {
            switch (notice)
            {
                case DiveNotice.Started: return "Empieza la inmersión.";
                case DiveNotice.StartedMovedAboard: return "Empieza la inmersión. Has pasado a bordo.";
                case DiveNotice.Ended: return "Inmersión terminada. La tienda del muelle está abierta.";
                case DiveNotice.SurfacedAway: return "La inmersión sigue. Termina al llegar al muelle.";
                case DiveNotice.GatheredEmpty: return "El submarino se alejaba vacío. Habéis vuelto a bordo.";
                default: return string.Empty;
            }
        }
    }
}
