using System;
using Submarine.Piloting;

namespace Submarine.Fauna
{
    /// <summary>Alguien acaba de asustarlo, por ejemplo al pescar a uno del grupo. Se anota como amenaza y se olvida al usarlo.</summary>
    [Serializable]
    public sealed class Startled : FishCondition
    {
        public override bool IsMet(FishContext fish)
        {
            if (fish.StartledBy == Seat.Nobody)
            {
                return false;
            }

            fish.Threat = fish.StartledBy;
            fish.StartledBy = Seat.Nobody;
            return true;
        }
    }
}
