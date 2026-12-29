using System.Collections.Generic;
using System.Globalization;
using Submarine.Player;

namespace Submarine.UI
{
    /// <summary>Textos de la estación de trajes, según Docs/UI.md.</summary>
    public static class SuitText
    {
        const float SecondsPerMinute = 60f;

        public const string Closed = "El traje se mejora en el muelle";

        public static string Money(int amount) => $"Dinero común: {amount}";

        public static string Name(Upgrade line)
        {
            switch (line)
            {
                case Upgrade.Cargo: return "Carga";
                case Upgrade.Oxygen: return "Oxígeno";
                case Upgrade.Fins: return "Aletas";
                case Upgrade.Armor: return "Armadura";
                case Upgrade.HarpoonWait: return "Espera del arpón";
                case Upgrade.HarpoonSpeed: return "Velocidad del arpón";
                default: return string.Empty;
            }
        }

        /// <param name="level">El actual.</param>
        public static (string name, string value, string done) Line(Upgrade line, int level, DiverSettings settings)
        {
            return ($"{Name(line)} · {level}/{SuitLevels.MaxLevel}", Value(line, level, settings), "Máximo");
        }

        static string Value(Upgrade line, int level, DiverSettings settings)
        {
            switch (line)
            {
                case Upgrade.Cargo:
                    return $"Espacios {Change(settings.SuitSlots, level)} · Peso {Change(settings.SuitWeights, level)}";
                case Upgrade.Oxygen: return $"{Change(settings.SuitOxygenTimes, level, SecondsPerMinute)} min";
                case Upgrade.Fins: return $"{Change(settings.SuitSwimSpeeds, level)} m/s";
                case Upgrade.Armor: return $"Un golpe quita {Change(settings.SuitHitLosses, level)} s";
                case Upgrade.HarpoonWait: return $"{Change(settings.SuitHarpoonWaits, level)} s";
                case Upgrade.HarpoonSpeed: return $"{Change(settings.SuitHarpoonSpeeds, level)} m/s";
                default: return string.Empty;
            }
        }

        // «6 → 7», o solo el último. El nivel 1 es la posición 0: la del siguiente coincide con el número del actual.
        static string Change(IReadOnlyList<int> values, int level)
        {
            return level < values.Count ? $"{values[level - 1]} → {values[level]}" : values[level - 1].ToString();
        }

        static string Change(IReadOnlyList<float> values, int level, float divisor = 1f)
        {
            var current = Decimal(values[level - 1] / divisor);
            return level < values.Count ? $"{current} → {Decimal(values[level] / divisor)}" : current;
        }

        static string Decimal(float value) => value.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',');
    }
}
