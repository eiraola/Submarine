using System;
using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>Un nivel de la mejora de velocidad. Solo afecta al avance y al retroceso.</summary>
    [Serializable]
    public struct SpeedLevel
    {
        [Tooltip("km/h, igual hacia delante y hacia atrás.")]
        [SerializeField, Min(0f)] float maxSpeedKmh;

        [Tooltip("m/s², al acelerar y al frenar.")]
        [SerializeField, Min(0f)] float acceleration;

        [Tooltip("Lo que cuesta pasar a este nivel desde el anterior.")]
        [SerializeField, Min(0)] int price;

        public SpeedLevel(float maxSpeedKmh, float acceleration, int price)
        {
            this.maxSpeedKmh = maxSpeedKmh;
            this.acceleration = acceleration;
            this.price = price;
        }

        public float MaxSpeedKmh => maxSpeedKmh;

        /// <summary>m/s.</summary>
        public float MaxSpeed => maxSpeedKmh / VesselSettings.KmhPerMetersPerSecond;
        public float Acceleration => acceleration;
        public int Price => price;
    }
}
