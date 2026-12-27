using System;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>El casco cerca de cualquiera del grupo, se mueva o no.</summary>
    [Serializable]
    public sealed class HullNear : FishCondition
    {
        [Tooltip("Metros hasta el casco, no hasta su centro.")]
        [SerializeField, Min(0f)] float distance = 15f;

        public override bool IsMet(FishContext fish) => fish.DistanceTo(fish.World.ClosestHullPoint(fish.Position)) <= distance;
    }
}
