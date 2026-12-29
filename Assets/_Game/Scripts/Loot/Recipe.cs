using System;
using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Loot
{
    /// <summary>Lo que se gasta en la cocina y lo que sale.</summary>
    [Serializable]
    public sealed class Recipe
    {
        [SerializeField] ItemStack[] ingredients;
        [SerializeField] ItemStack result;

        public IReadOnlyList<ItemStack> Ingredients => ingredients;
        public ItemStack Result => result;
    }
}
