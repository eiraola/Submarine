using System;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Piloting
{
    public enum RadarShape : byte
    {
        Dot,

        /// <summary>Una brecha. Se ve desde las dos capas.</summary>
        Ring
    }

    public enum RadarSize : byte
    {
        Small,
        Medium,
        Large
    }

    /// <summary>Algo detectado, tal como viaja por la red. Fijo en el mundo hasta que caduca.</summary>
    public struct RadarContact : INetworkSerializeByMemcpy, IEquatable<RadarContact>
    {
        /// <summary>El orden de su <see cref="RadarTarget"/> en <see cref="Radar.Targets"/>.</summary>
        public byte Id;
        public RadarShape Shape;
        public Vector3 Position;

        /// <summary>Segundos del reloj de red.</summary>
        public double DetectedAt;

        public bool Equals(RadarContact other)
        {
            return Id == other.Id
                && Shape == other.Shape
                && Position == other.Position
                && DetectedAt == other.DetectedAt;
        }
    }
}
