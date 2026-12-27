using System;
using System.Collections.Generic;

namespace Submarine.Fauna
{
    /// <summary>
    /// Cuándo le toca otro tiburón a cada jugador. Solo se espera mientras falta alguno: quien deja de contarse vuelve a empezar.
    /// </summary>
    public sealed class SharkWaits
    {
        // Hora en la que toca. Cada paso llena la otra con los que siguen esperando.
        Dictionary<ulong, double> times = new Dictionary<ulong, double>();
        Dictionary<ulong, double> next = new Dictionary<ulong, double>();

        /// <summary>Le falta algún tiburón. Una vez por jugador en cada paso.</summary>
        /// <param name="wait">Segundos a su profundidad. Si es menos de lo que le quedaba, pasa a ser lo que le queda.</param>
        /// <returns>Cierto si ya ha esperado bastante.</returns>
        public bool Count(ulong player, float wait, double now)
        {
            var time = now + wait;
            if (times.TryGetValue(player, out var previous))
            {
                time = Math.Min(time, previous);
            }

            next[player] = time;
            return now >= time;
        }

        /// <summary>Acaba el paso y olvida a quienes no se han contado en él.</summary>
        public void EndStep()
        {
            (times, next) = (next, times);
            next.Clear();
        }

        /// <summary>Le ha aparecido un tiburón: si aún le falta otro, espera de nuevo entera.</summary>
        public void Restart(ulong player) => times.Remove(player);

        /// <summary>No había sitio: vuelve a intentarlo a esta hora.</summary>
        public void Delay(ulong player, double time) => times[player] = time;

        /// <summary>Segundos que le quedan. Null si no espera.</summary>
        public double? LeftFor(ulong player, double now) => times.TryGetValue(player, out var time) ? Math.Max(0d, time - now) : null;
    }
}
