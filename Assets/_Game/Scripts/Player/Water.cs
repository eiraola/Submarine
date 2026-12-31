using Submarine.Piloting;
using Submarine.World;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Dónde está el agua respecto a un jugador. Las alturas son del mundo y los pies, la raíz del avatar.</summary>
    public static class Water
    {
        /// <summary>El plano que se ve, 1 m bajo la profundidad 0.</summary>
        public static float Height => SeaLevel.Height - 1f;
        public const float EyeHeight = 1.6f;

        /// <summary>Pies de quien flota, con los ojos a 0,3 m sobre el agua. Nadando no se sube más.</summary>
        public static float FloatingFeet => Height + 0.3f - EyeHeight;

        /// <summary>La copia de la cabina puede quedar por debajo de la superficie de una fosa: a bordo no se está en el agua.</summary>
        public static bool IsInWater(Vector3 feet) => feet.y < Height && !Vessel.IsInCabin(feet);

        /// <summary>En el agua y fuera de las bases, que están bajo ella.</summary>
        public static bool IsInOpenWater(Vector3 feet) => IsInWater(feet) && !WorldInteriors.IsInside(feet);

        public static bool AreEyesUnder(Vector3 feet) => feet.y + EyeHeight < Height && !Vessel.IsInCabin(feet);
    }
}
