using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>Un punto del mundo que el radar detecta.</summary>
    public readonly struct RadarTarget
    {
        public readonly RadarShape Shape;

        /// <summary>Metros. La medida horizontal mayor: decide el tamaño en la pantalla.</summary>
        public readonly float Width;
        public readonly Vector3 Position;

        public RadarTarget(RadarShape shape, float width, Vector3 position)
        {
            Shape = shape;
            Width = width;
            Position = position;
        }
    }
}
