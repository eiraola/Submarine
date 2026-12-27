using System;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Ya ha embestido tantas veces, acertara o no.</summary>
    [Serializable]
    public sealed class ChargesSpent : FishCondition
    {
        [SerializeField, Min(1)] int count = 3;

        public override bool IsMet(FishContext fish) => fish.Charges >= count;
    }
}
