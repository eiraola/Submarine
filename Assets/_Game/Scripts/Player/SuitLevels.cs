using System;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// El nivel de cada línea del traje. Guarda las mejoras compradas, así que el valor por defecto es el traje inicial,
    /// también en los guardados que no lo tienen.
    /// </summary>
    [Serializable]
    public struct SuitLevels : INetworkSerializeByMemcpy, IEquatable<SuitLevels>
    {
        /// <summary>El nivel inicial es el 1. Las tablas de <see cref="DiverSettings"/> tienen un valor por nivel.</summary>
        public const int MaxLevel = 5;

        const int LineCount = Upgrade.HarpoonSpeed - Upgrade.Cargo + 1;
        const int BitsPerLine = 4;
        const int LineMask = (1 << BitsPerLine) - 1;

        [SerializeField] int bought;

        /// <summary>Falso si es de todo el submarino.</summary>
        public static bool IsLine(Upgrade upgrade) => upgrade >= Upgrade.Cargo;

        /// <summary>De 1 a <see cref="MaxLevel"/>.</summary>
        public readonly int LevelOf(Upgrade line) => (bought >> ShiftOf(line) & LineMask) + 1;

        public readonly SuitLevels With(Upgrade line, int level)
        {
            var shift = ShiftOf(line);
            return new SuitLevels { bought = bought & ~(LineMask << shift) | level - 1 << shift };
        }

        /// <summary>Falso si algún nivel no está en las tablas.</summary>
        public readonly bool IsValid()
        {
            for (var line = Upgrade.Cargo; line <= Upgrade.HarpoonSpeed; line++)
            {
                if (LevelOf(line) > MaxLevel)
                {
                    return false;
                }
            }

            return bought >> LineCount * BitsPerLine == 0;
        }

        public readonly bool Equals(SuitLevels other) => bought == other.bought;

        static int ShiftOf(Upgrade line) => (line - Upgrade.Cargo) * BitsPerLine;
    }
}
