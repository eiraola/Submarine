using System;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Un cebo en el agua, tal como viaja por la red.</summary>
    public struct BaitEntry : INetworkSerializeByMemcpy, IEquatable<BaitEntry>
    {
        /// <summary>Reloj de red.</summary>
        public double EndTime;
        public Vector3 Position;

        /// <summary>Desde 1. No se repite en la sesión.</summary>
        public ushort Id;

        // Todos los campos y exactos: Netcode no envía un cambio si el valor nuevo es igual.
        public bool Equals(BaitEntry other)
        {
            return EndTime.Equals(other.EndTime) && Position.Equals(other.Position) && Id == other.Id;
        }
    }
}
