using System;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>
    /// Un grupo de atunes o un tiburón, tal como viaja por la red: el tramo recto que recorre, con su hora de salida.
    /// </summary>
    // 56 bytes: 50 y los que faltan hasta un múltiplo de 8.
    public struct FishEntry : INetworkSerializeByMemcpy, IEquatable<FishEntry>
    {
        /// <summary>Reloj de red del anfitrión.</summary>
        public double StartTime;

        /// <summary>Cliente al que encara. <see cref="Piloting.Seat.Nobody"/> si ninguno.</summary>
        public ulong TargetId;

        /// <summary>Del centro del grupo o del tiburón.</summary>
        public Vector3 From, To;

        /// <summary>Segundos. Pasados, se queda en <see cref="To"/>.</summary>
        public float Duration;

        /// <summary>Desde 1. No se repite en la sesión.</summary>
        public ushort Id;
        public FishState State;

        /// <summary>Embestidas que lleva, con la actual.</summary>
        public byte Charge;

        /// <summary>Su puesto en <see cref="FaunaField"/> y en <see cref="FaunaViews"/>.</summary>
        public byte Species;

        /// <summary>Los que ya no están, pescados: un bit por pez del grupo.</summary>
        public byte Gone;

        /// <param name="fish">Su puesto en el grupo, desde 0.</param>
        public bool IsGone(int fish) => (Gone & (1 << fish)) != 0;

        /// <summary>Si no queda ninguno.</summary>
        /// <param name="size">Los que eran.</param>
        public bool IsEmpty(int size) => Gone == (1 << size) - 1;

        /// <summary>Reloj de red.</summary>
        public double EndTime => StartTime + Duration;

        /// <summary>Nunca se sale del tramo: si el siguiente tarda en llegar, espera al final.</summary>
        /// <param name="time">Reloj de red.</param>
        public Vector3 PositionAt(double time)
        {
            return time >= EndTime ? To : Vector3.Lerp(From, To, (float)((time - StartTime) / Duration));
        }

        // Todos los campos y exactos: Netcode no envía un cambio si el valor nuevo es igual.
        public bool Equals(FishEntry other)
        {
            return StartTime.Equals(other.StartTime)
                && TargetId == other.TargetId
                && From.Equals(other.From)
                && To.Equals(other.To)
                && Duration.Equals(other.Duration)
                && Id == other.Id
                && State == other.State
                && Charge == other.Charge
                && Species == other.Species
                && Gone == other.Gone;
        }
    }
}
