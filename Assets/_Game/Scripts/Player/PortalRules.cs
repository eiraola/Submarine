using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Reglas de los portales, sin estado. Cada conjunto de sitios es una máscara, con un bit por sitio.</summary>
    public static class PortalRules
    {
        // Metros desde el borde. La cápsula del jugador, tocando por la cabeza o los pies, tiene el centro a 0,98.
        const float TouchMargin = 1f;

        /// <summary>
        /// Al azar, hasta dos sitios de la primera capa y, la mitad de las veces, uno de la segunda.
        /// Sin ninguno libre en la primera, no sale ninguno.
        /// </summary>
        /// <param name="previous">Los del reparto anterior: no se repiten.</param>
        /// <param name="blocked">Los que no se pueden usar.</param>
        /// <param name="firstLayer">Los de la primera capa.</param>
        public static byte Choose(int siteCount, int previous, int blocked, int firstLayer, System.Random random)
        {
            var candidates = ((1 << siteCount) - 1) & ~(previous | blocked);
            var first = PickOne(candidates & firstLayer, random);
            if (first == 0)
            {
                return 0;
            }

            var chosen = first | PickOne(candidates & firstLayer & ~first, random);
            if (random.Next(2) == 0)
            {
                chosen |= PickOne(candidates & ~firstLayer, random);
            }

            return (byte)chosen;
        }

        /// <returns>0 si no hay ninguno.</returns>
        static int PickOne(int sites, System.Random random)
        {
            var count = 0;
            for (var left = sites; left != 0; left &= left - 1)
            {
                count++;
            }

            for (var skip = count == 0 ? 0 : random.Next(count); skip > 0; skip--)
            {
                sites &= sites - 1;
            }

            // El bit más bajo de los que quedan.
            return sites & -sites;
        }

        /// <param name="point">Centro del casco.</param>
        public static bool IsInside(Vector3 center, float radius, Vector3 point) => Vector3.Distance(center, point) < radius;

        /// <param name="point">Centro de la cápsula del jugador.</param>
        public static bool IsTouching(Vector3 center, float radius, Vector3 point)
        {
            return Vector3.Distance(center, point) < radius + TouchMargin;
        }

        /// <summary>Empieza al tocar la esfera y sigue hasta alejarse del borde.</summary>
        /// <param name="pushDistance">Metros desde el borde a los que termina.</param>
        /// <param name="direction">Hacia fuera. Desde el centro exacto, hacia arriba.</param>
        public static bool TryRepel(Vector3 center, float radius, float pushDistance, Vector3 point, bool wasRepelled,
            out Vector3 direction)
        {
            var isRepelled = IsTouching(center, radius, point)
                || (wasRepelled && Vector3.Distance(center, point) < radius + pushDistance);
            direction = isRepelled ? (point - center).normalized : Vector3.zero;
            if (isRepelled && direction == Vector3.zero)
            {
                direction = Vector3.up;
            }

            return isRepelled;
        }
    }
}
