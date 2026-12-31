using System;
using System.Globalization;
using Submarine.Piloting;
using Submarine.Player;

namespace Submarine.UI
{
    /// <summary>Textos de la tienda, de los avisos comunes y de la partida guardada, según Docs/UI.md.</summary>
    public static class StoreText
    {
        // A la que se llega con cada nivel de profundidad, desde el 2.
        static readonly string[] DeeperLayers = { "segunda", "tercera", "cuarta" };

        public static string Money(int amount) => $"Dinero: {amount}";

        /// <param name="value">Lo que se cobra por todas.</param>
        public static string Cargo(int cogs, int value)
        {
            return cogs == 0 ? "Baúl: vacío" : $"Baúl: {Cogs(cogs)} · Valor: {value}";
        }

        public static string Carried(int cogs)
        {
            return cogs == 1
                ? "Llevas 1 rueda: déjala en el baúl para venderla"
                : $"Llevas {cogs} ruedas: déjalas en el baúl para venderlas";
        }

        /// <summary>El nombre, el efecto y lo que se lee en lugar del precio si ya no queda nada que comprar.</summary>
        /// <param name="level">El actual. En una estación, 0 si no está comprada.</param>
        public static (string name, string value, string done) Line(Upgrade upgrade, int level, VesselSettings settings)
        {
            switch (upgrade)
            {
                case Upgrade.Depth:
                    var depths = settings.DepthLevels;
                    var depth = $"Profundidad: {depths[level - 1].MaxDepth:0}";
                    return level < depths.Count
                        ? ($"{depth} → {depths[level].MaxDepth:0} m", $"Necesaria para la {DeeperLayers[level - 1]} capa", string.Empty)
                        : ($"{depth} m", MaxLevel(level), "Máximo");
                case Upgrade.Speed:
                    var speeds = settings.SpeedLevels;
                    var speed = $"Velocidad: {speeds[level - 1].MaxSpeedKmh:0}";
                    return level < speeds.Count
                        ? ($"{speed} → {speeds[level].MaxSpeedKmh:0} km/h", $"Nivel {level + 1}, con toda la energía", string.Empty)
                        : ($"{speed} km/h", MaxLevel(level), "Máximo");
                case Upgrade.SuitStation:
                    return ("Estación de trajes", level == 0 ? "Mejora el traje de cada uno" : "Ya está en la sala de carga", "Comprada");
                case Upgrade.Kitchen:
                    return ("Cocina", level == 0 ? "Prepara cebos y platos" : "Ya está en su sala", "Comprada");
                case Upgrade.Periscope:
                    return ("Periscopio", level == 0 ? "Mira fuera desde la cabina" : "Ya está en la cabina", "Comprado");
                default:
                    return default;
            }
        }

        static string MaxLevel(int level) => $"Nivel {level}, el mayor disponible";

        public static string Missing(int amount) => $"Faltan {amount}";

        /// <returns>Vacío si salió bien: basta con los datos nuevos y el aviso común.</returns>
        public static string Refusal(StoreAnswer answer)
        {
            switch (answer)
            {
                case StoreAnswer.TrunkEmpty: return "El baúl está vacío";
                case StoreAnswer.AlreadyBought: return "Ya está comprado";
                case StoreAnswer.NoMoney: return "No queda dinero suficiente";
                case StoreAnswer.Closed: return "La tienda está cerrada";
                default: return string.Empty;
            }
        }

        public static string Notice(CrewNotice notice)
        {
            switch (notice.Kind)
            {
                case CrewNoticeKind.Sold: return $"{notice.PlayerName} ha vendido {Cogs(notice.Cogs)} por {notice.Amount}";
                case CrewNoticeKind.Bought: return $"{notice.PlayerName} {Bought(notice.Upgrade, notice.Level)}";
                case CrewNoticeKind.CogsInTrunk: return $"Las ruedas de {notice.PlayerName} están en el baúl";
                case CrewNoticeKind.CogsInWater: return $"Las ruedas de {notice.PlayerName} han quedado en el agua";
                case CrewNoticeKind.SaveFailed: return "No se ha podido guardar";
                case CrewNoticeKind.Died:
                    return $"{notice.PlayerName} ha muerto a {DiveHudText.RoundDepth(notice.Depth)} m de profundidad";
                case CrewNoticeKind.BodyLost:
                    return $"No se ha llegado a tiempo: {notice.PlayerName} volverá en el muelle";
                case CrewNoticeKind.Revived: return $"{notice.PlayerName} ha reanimado a {notice.OtherName}";
                case CrewNoticeKind.Fault: return RepairText.FaultOpened(notice.FaultLevel, notice.Amount);
                case CrewNoticeKind.Pressure: return ExpeditionHudText.PressureHit(ExpeditionHudText.RoundUp(notice.HullLoss));
                case CrewNoticeKind.MapChanged: return "El Foso ha cambiado. Conserváis el dinero, las mejoras y la carga";
                default: return string.Empty;
            }
        }

        static string Bought(Upgrade upgrade, int level)
        {
            switch (upgrade)
            {
                case Upgrade.Depth: return $"ha comprado Profundidad, nivel {level}";
                case Upgrade.Speed: return $"ha comprado Velocidad, nivel {level}";
                case Upgrade.SuitStation: return "ha comprado la estación de trajes";
                case Upgrade.Kitchen: return "ha comprado la cocina";
                case Upgrade.Periscope: return "ha comprado el periscopio";
                default: return $"ha mejorado su traje: {SuitText.Name(upgrade)}, nivel {level}";
            }
        }

        /// <param name="savedAt">En hora local.</param>
        public static string Saved(DateTime savedAt, int money, int speedLevel)
        {
            var date = savedAt.ToString("dd/MM/yyyy, HH:mm", CultureInfo.InvariantCulture);
            return $"Guardada: {date} · {Money(money)} · {Speed(speedLevel)}";
        }

        static string Cogs(int count) => count == 1 ? "1 rueda" : $"{count} ruedas";

        static string Speed(int level) => $"Velocidad: nivel {level}";
    }
}
