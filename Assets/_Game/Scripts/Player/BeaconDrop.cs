using System;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>La baliza de regreso, tal como viaja por la red.</summary>
    public struct BeaconDrop : INetworkSerializeByMemcpy, IEquatable<BeaconDrop>
    {
        public bool IsDropped;
        public Vector3 Position;

        public bool Equals(BeaconDrop other) => IsDropped == other.IsDropped && Position == other.Position;
    }
}
