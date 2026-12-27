using System;
using System.Globalization;
using Submarine.Player;

namespace Submarine.UI
{
    /// <summary>Textos de la tienda, de los avisos comunes y de la partida guardada, según Docs/UI.md.</summary>
    public static class StoreText
    {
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

        /// <param name="level">El que se compra.</param>
        public static string Upgrade(int level, float currentKmh, float nextKmh, int price)
        {
            return $"{Speed(level)} · {currentKmh:0} → {nextKmh:0} km/h al 100 % de energía · Precio: {price}";
        }

        public static string MaxUpgrade(int level, float kmh) => $"{Speed(level)} · {kmh:0} km/h al 100 % de energía · Máximo disponible";

        public static string Missing(int amount) => $"Faltan {amount}";

        /// <returns>Vacío si salió bien: basta con los datos nuevos y el aviso común.</returns>
        public static string Refusal(StoreAnswer answer)
        {
            switch (answer)
            {
                case StoreAnswer.TrunkEmpty: return "El baúl está vacío";
                case StoreAnswer.AlreadyBought: return "Ya está comprado";
                case StoreAnswer.Closed: return "La tienda está cerrada";
                default: return string.Empty;
            }
        }

        public static string Notice(CrewNotice notice)
        {
            switch (notice.Kind)
            {
                case CrewNoticeKind.Sold: return $"{notice.PlayerName} ha vendido {Cogs(notice.Cogs)} por {notice.Amount}";
                case CrewNoticeKind.Bought: return $"{notice.PlayerName} ha comprado Velocidad, nivel {notice.SpeedLevel}";
                case CrewNoticeKind.CogsInTrunk: return $"Las ruedas de {notice.PlayerName} están en el baúl";
                case CrewNoticeKind.CogsInWater: return $"Las ruedas de {notice.PlayerName} han quedado en el agua";
                case CrewNoticeKind.SaveFailed: return "No se ha podido guardar";
                case CrewNoticeKind.Died:
                    return $"{notice.PlayerName} ha muerto a {DiveHudText.RoundDepth(notice.Depth)} m de profundidad";
                case CrewNoticeKind.BodyLost:
                    return $"No se ha llegado a tiempo: {notice.PlayerName} volverá en el muelle";
                case CrewNoticeKind.Revived: return $"{notice.PlayerName} ha reanimado a {notice.OtherName}";
                case CrewNoticeKind.Fault: return RepairText.FaultOpened(notice.FaultLevel, notice.Amount);
                case CrewNoticeKind.MapChanged: return "El Foso ha cambiado. Conserváis el dinero, la mejora y la carga";
                default: return string.Empty;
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
