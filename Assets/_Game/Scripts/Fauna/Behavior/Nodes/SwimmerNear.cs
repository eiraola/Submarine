using System;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Un nadador cerca de cualquiera del grupo, aunque no lo vean. Se anota como amenaza el más cercano.</summary>
    [Serializable]
    public sealed class SwimmerNear : FishCondition
    {
        [Tooltip("Metros.")]
        [SerializeField, Min(0f)] float distance = 6f;

        public override bool IsMet(FishContext fish)
        {
            var nearest = distance;
            var isNear = false;
            foreach (var swimmer in fish.World.Swimmers)
            {
                var separation = fish.DistanceTo(swimmer.Position);
                if (separation <= nearest)
                {
                    nearest = separation;
                    isNear = true;
                    fish.Threat = swimmer.Id;
                }
            }

            return isNear;
        }
    }
}
