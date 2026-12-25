using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Puntería sobre los rectángulos de una pared: las filas del panel de energía y las averías.
    /// En el espacio de la pared: metros desde su centro, y quien la mira está en -Z.
    /// </summary>
    public static class WallAim
    {
        /// <summary>El rectángulo que corta el rayo. No vale por detrás.</summary>
        /// <param name="direction">De longitud 1.</param>
        /// <returns>-1 si ninguno.</returns>
        public static int RowAt(Vector3 origin, Vector3 direction, float range, IReadOnlyList<Rect> rows)
        {
            if (origin.z >= 0f || direction.z <= 0f)
            {
                return -1;
            }

            var distance = -origin.z / direction.z;
            if (distance > range)
            {
                return -1;
            }

            var point = origin + direction * distance;
            for (var i = 0; i < rows.Count; i++)
            {
                if (rows[i].Contains(point))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Hasta el punto más cercano de un rectángulo centrado: nunca está más lejos que el punto mirado.</summary>
        /// <param name="size">Ancho y alto.</param>
        public static float Distance(Vector3 point, Vector2 size)
        {
            var half = size / 2f;
            var nearest = new Vector3(Mathf.Clamp(point.x, -half.x, half.x), Mathf.Clamp(point.y, -half.y, half.y), 0f);
            return Vector3.Distance(point, nearest);
        }
    }
}
