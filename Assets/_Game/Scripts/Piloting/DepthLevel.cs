using System;
using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>Un nivel de la mejora de profundidad.</summary>
    [Serializable]
    public struct DepthLevel
    {
        [Tooltip("Metros que aguanta el casco.")]
        [SerializeField, Min(0f)] float maxDepth;

        [Tooltip("Lo que cuesta pasar a este nivel desde el anterior.")]
        [SerializeField, Min(0)] int price;

        public DepthLevel(float maxDepth, int price)
        {
            this.maxDepth = maxDepth;
            this.price = price;
        }

        public float MaxDepth => maxDepth;
        public int Price => price;
    }
}
