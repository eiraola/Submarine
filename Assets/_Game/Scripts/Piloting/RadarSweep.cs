using System;
using Unity.Netcode;

namespace Submarine.Piloting
{
    /// <summary>El último barrido.</summary>
    public struct RadarSweep : INetworkSerializeByMemcpy, IEquatable<RadarSweep>
    {
        /// <summary>Segundos del reloj de red.</summary>
        public double StartTime;

        /// <summary>Grados respecto a la proa, de 0 a 360. Positivo a la derecha.</summary>
        public float Direction;

        /// <summary>De 0 a 1. La energía del radar al empezar: fija el alcance y la apertura de este barrido.</summary>
        public float Power;

        public bool Equals(RadarSweep other)
        {
            return StartTime == other.StartTime && Direction == other.Direction && Power == other.Power;
        }
    }
}
