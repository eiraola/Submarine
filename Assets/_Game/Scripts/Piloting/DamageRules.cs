using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>Cuánto daña un golpe y qué avería abre.</summary>
    public static class DamageRules
    {
        /// <summary>Vida que quitaría sin escudos.</summary>
        /// <param name="speed">m/s contra la superficie.</param>
        public static float ForceOf(float speed, DamageSettings settings)
        {
            return Mathf.Max(0f, speed - settings.SafeSpeed) * settings.DamagePerSpeed;
        }

        /// <summary>Vida que quita con los escudos.</summary>
        /// <param name="shieldPower">De 0 a 1.</param>
        public static float LossOf(float force, float shieldPower, DamageSettings settings)
        {
            return force * (1f - settings.ShieldReduction * shieldPower);
        }

        /// <summary>El nivel de la avería que abre, o 0 si no abre. Con la misma tirada, más daño nunca da menos nivel.</summary>
        /// <param name="loss">Vida que quita el choque entero.</param>
        /// <param name="roll">De 0 a 1, sin llegar a 1.</param>
        public static int LevelOf(float loss, double roll, DamageSettings settings)
        {
            var share = loss / settings.MaxHull;
            if (share < settings.FaultShare)
            {
                return 0;
            }

            var odds = settings.FaultOdds[0];
            for (var i = 1; i < settings.FaultOdds.Count && share >= settings.FaultOdds[i].MinShare; i++)
            {
                odds = settings.FaultOdds[i];
            }

            return PickLevel(odds, roll);
        }

        // Presión

        /// <summary>Pasado el margen, el casco sufre.</summary>
        /// <param name="excess">Metros por debajo del límite.</param>
        public static bool IsPressed(float excess, DamageSettings settings) => excess > settings.PressureMargin;

        /// <summary>Vida que quita cada golpe. Los escudos no protegen.</summary>
        /// <param name="excess">Metros por debajo del límite, con el margen.</param>
        public static float PressureLossOf(float excess, DamageSettings settings)
        {
            return settings.PressureDamage + settings.PressureDamagePerHundred * excess / 100f;
        }

        /// <summary>El nivel de la avería que abre cada golpe: las filas de los choques, una cada ciertos metros.</summary>
        /// <param name="excess">Metros por debajo del límite, con el margen.</param>
        /// <param name="roll">De 0 a 1, sin llegar a 1.</param>
        public static int PressureLevelOf(float excess, double roll, DamageSettings settings)
        {
            var row = Mathf.Min((int)(excess / settings.PressureMetersPerRow), settings.FaultOdds.Count - 1);
            return PickLevel(settings.FaultOdds[row], roll);
        }

        static int PickLevel(FaultOdds odds, double roll)
        {
            var percent = roll * 100.0;
            return percent < odds.Level1 ? 1
                : percent < odds.Level1 + odds.Level2 ? 2
                : 3;
        }
    }
}
