using Submarine.World;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Dónde está el agua respecto a un jugador. Las alturas son del mundo y los pies, la raíz del avatar.</summary>
    public static class Water
    {
        /// <summary>El plano que se ve.</summary>
        public const float Height = -1f;
        public const float EyeHeight = 1.6f;

        /// <summary>Pies de quien flota, con los ojos a 0,3 m sobre el agua. Nadando no se sube más.</summary>
        public const float FloatingFeet = Height + 0.3f - EyeHeight;

        public static bool IsInWater(Vector3 feet) => feet.y < Height;

        /// <summary>En el agua y fuera de las bases, que están bajo ella.</summary>
        public static bool IsInOpenWater(Vector3 feet) => IsInWater(feet) && !WorldInteriors.IsInside(feet);

        public static bool AreEyesUnder(Vector3 feet) => feet.y + EyeHeight < Height;
    }
}
