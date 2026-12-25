using System;
using Unity.Netcode;

namespace Submarine.Piloting
{
    /// <summary>Lo que todos leen del submarino. El cero es exacto.</summary>
    public struct VesselState : INetworkSerializeByMemcpy, IEquatable<VesselState>
    {
        /// <summary>Metros. En la superficie, 0.</summary>
        public float Depth;
        public VesselMotion Motion;

        public bool Equals(VesselState other)
        {
            return Depth == other.Depth
                && Motion.Forward == other.Motion.Forward
                && Motion.Turn == other.Motion.Turn
                && Motion.Vertical == other.Motion.Vertical;
        }
    }
}
