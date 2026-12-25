using System;
using Unity.Collections;
using Unity.Netcode;

namespace Submarine.Player
{
    public enum MatchPhase : byte
    {
        Playing,

        /// <summary>No queda nadie vivo conectado, pero falta alguien vivo.</summary>
        Waiting,
        Ended
    }

    /// <summary>Estado de la partida que ven todos.</summary>
    public struct MatchInfo : INetworkSerializeByMemcpy, IEquatable<MatchInfo>
    {
        public MatchPhase Phase;

        /// <summary>Esperando, a quién. Terminada, el último que murió o, si se ha destruido el submarino, quien lo pilotaba.</summary>
        public FixedString128Bytes Names;

        /// <summary>Hasta cuándo se espera, en tiempo del servidor.</summary>
        public double Deadline;

        /// <summary>Metros bajo la superficie del último que murió o del submarino destruido.</summary>
        public float DeathDepth;

        /// <summary>Las ruedas del baúl al terminar.</summary>
        public int Cogs;

        /// <summary>Terminada porque el casco se ha quedado sin vida.</summary>
        public bool IsDestroyed;

        public bool Equals(MatchInfo other)
        {
            return Phase == other.Phase && Names == other.Names && Deadline == other.Deadline
                && DeathDepth == other.DeathDepth && Cogs == other.Cogs && IsDestroyed == other.IsDestroyed;
        }
    }
}
