using System.Collections.Generic;
using Submarine.Loot;
using Submarine.Player;
using UnityEngine;

namespace Submarine.UI
{
    /// <summary>Textos de la cocina y de los efectos de la comida.</summary>
    public static class KitchenText
    {
        const float SecondsPerMinute = 60f;

        public const string NoSlots = "No te quedan espacios";

        /// <summary>El nombre y para qué sirve.</summary>
        public static string Recipe(LootItem result, DiverSettings diver)
        {
            switch (result.Effect)
            {
                case ItemEffect.Bait: return $"{result.Name} · Distrae a los tiburones";
                case ItemEffect.Resistance: return $"{result.Name} · {result.EffectTime / SecondsPerMinute:0} min a medio daño";
                case ItemEffect.Swim: return $"{result.Name} · Nadas un {Percent(diver.FoodSwimFactor)} % más";
                default: return result.Name;
            }
        }

        /// <summary>«Atún 1/2, falta 1 · Alga 1/1»: lo que lleva y lo que pide.</summary>
        public static string Ingredients(Recipe recipe, Inventory items, LootSettings settings)
        {
            var parts = new List<string>();
            foreach (var ingredient in recipe.Ingredients)
            {
                var count = items.CountOf(ingredient.Item);
                var part = $"{settings.Items[ingredient.Item].Name} {count}/{ingredient.Count}";
                var lacking = ingredient.Count - count;
                parts.Add(lacking <= 0 ? part : $"{part}, {(lacking == 1 ? "falta" : "faltan")} {lacking}");
            }

            return string.Join(" · ", parts);
        }

        public static string Cooking(string name) => $"Cocinando: {name}. Si cierras, se cancela.";

        public static string Done(string name) => $"Listo: {name}";

        // Efectos

        /// <summary>«Nado +30 %: 1:12».</summary>
        public static string SwimEffect(int seconds, DiverSettings diver) =>
            $"Nado +{Percent(diver.FoodSwimFactor)} %: {ExpeditionHudText.RescueTime(seconds)}";

        public static string ResistanceEffect(int seconds) => $"Resistencia: {ExpeditionHudText.RescueTime(seconds)}";

        /// <summary>Al más cercano, porque el reloj de un cliente va un poco por detrás. Mientras quede algo no se lee 0.</summary>
        public static int Seconds(float left) => left <= 0f ? 0 : Mathf.Max(1, Mathf.RoundToInt(left));

        static int Percent(float factor) => Mathf.RoundToInt((factor - 1f) * 100f);
    }
}
