using System;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Un cebo cerca, aunque no lo vea. Se anota el más cercano.</summary>
    [Serializable]
    public sealed class BaitNear : FishCondition
    {
        [Tooltip("Metros.")]
        [SerializeField, Min(0f)] float distance = 40f;

        public override bool IsMet(FishContext fish)
        {
            var nearest = distance;
            var isNear = false;
            foreach (var bait in fish.World.Baits)
            {
                var separation = fish.DistanceTo(bait.Position);
                if (separation <= nearest)
                {
                    nearest = separation;
                    isNear = true;
                    fish.Bait = bait.Id;
                }
            }

            return isNear;
        }
    }
}
