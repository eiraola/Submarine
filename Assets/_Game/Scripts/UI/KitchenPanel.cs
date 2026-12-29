using Submarine.Loot;
using Submarine.Player;
using UnityEngine.UIElements;

namespace Submarine.UI
{
    /// <summary>Rellena kitchenScreen y pide cocinar con lo que lleva este jugador.</summary>
    public sealed class KitchenPanel : StationPanel
    {
        // En el orden de LootSettings.Recipes.
        static readonly string[] Rows = { "recipeBait1", "recipeBait2", "recipeBait3", "recipeGuard", "recipeSwim1", "recipeSwim2" };

        readonly StationLine[] lines = new StationLine[Rows.Length];
        VisualElement cookingPanel, cookingFill;
        Label cookingText;

        // Lo que hay escrito, para no crear otro texto si no cambia. Null: nada todavía.
        (Inventory items, int recipe)? shown;

        protected override OpenPanel Panel => OpenPanel.Kitchen;
        PlayerInventory Inventory => Avatar.Inventory;

        protected override void FindElements(VisualElement root)
        {
            for (var i = 0; i < Rows.Length; i++)
            {
                var recipe = i;
                lines[i] = new StationLine(root.Q(Rows[i]));
                lines[i].HideCost("Cocinar");
                AddButton(lines[i].Button, () => Cook(recipe));
            }

            cookingPanel = root.Q("cookingPanel");
            cookingText = root.Q<Label>("cookingText");
            cookingFill = root.Q("cookingFill");
            SetFooter(root.Q<Label>("kitchenMessage"), root.Q<Button>("kitchenCloseButton"));
        }

        protected override void OnAvatarFound() => Inventory.Cooked += OnCooked;

        protected override void OnAvatarLost() => Inventory.Cooked -= OnCooked;

        void Cook(int recipe)
        {
            // Los botones no se deshabilitan mientras cocina, para no perder el foco: se ignoran.
            if (Interaction.CookingRecipe >= 0)
            {
                return;
            }

            if (Inventory.CanCook(Inventory.Settings.Recipes[recipe]))
            {
                Interaction.StartCooking(recipe);
            }
            else
            {
                ShowMessage(KitchenText.NoSlots);
            }
        }

        void OnCooked(int recipe, bool isDone)
        {
            // Los ingredientes se comprueban al pulsar y solo los gasta la cocina: si no sale, es por el sitio.
            var settings = Inventory.Settings;
            ShowMessage(isDone ? KitchenText.Done(settings.Items[settings.Recipes[recipe].Result.Item].Name) : KitchenText.NoSlots);
        }

        protected override void Forget() => shown = null;

        protected override void Refresh()
        {
            cookingFill.style.width = Length.Percent(Interaction.CookingProgress * 100f);
            var data = (Inventory.Items, Interaction.CookingRecipe);
            if (shown.HasValue && shown.Value.Equals(data))
            {
                return;
            }

            shown = data;
            var settings = Inventory.Settings;
            for (var i = 0; i < lines.Length; i++)
            {
                var recipe = settings.Recipes[i];
                lines[i].Show(KitchenText.Recipe(settings.Items[recipe.Result.Item], Avatar.Suit.Settings),
                    KitchenText.Ingredients(recipe, Inventory.Items, settings), Inventory.Items.HasIngredients(recipe));
            }

            var isCooking = Interaction.CookingRecipe >= 0;
            SetVisible(cookingPanel, isCooking);
            if (isCooking)
            {
                cookingText.text = KitchenText.Cooking(settings.Items[settings.Recipes[Interaction.CookingRecipe].Result.Item].Name);
            }
        }
    }
}
