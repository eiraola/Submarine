using Submarine.Loot;
using Submarine.Player;
using UnityEngine.UIElements;

namespace Submarine.UI
{
    /// <summary>Rellena storeScreen y pide las ventas y compras de este jugador.</summary>
    public sealed class StorePanel : StationPanel
    {
        Label storeMoney, storeCargo, storeCarried;
        Button sellButton;

        // Lo que hay escrito, para no crear otro texto si no cambia. Null: nada todavía.
        (int money, int cogs, int carried, int speedLevel, int depthLevel, byte stations)? shown;

        protected override OpenPanel Panel => OpenPanel.Store;
        protected override string ClosedText => StoreText.Refusal(StoreAnswer.Closed);

        protected override void FindElements(VisualElement root)
        {
            storeMoney = root.Q<Label>("storeMoney");
            storeCargo = root.Q<Label>("storeCargo");
            storeCarried = root.Q<Label>("storeCarried");
            sellButton = root.Q<Button>("sellButton");
            AddButton(sellButton, () => Ask(() => Store.SellRpc()));
            AddLine(root.Q("storeDepth"), Upgrade.Depth);
            AddLine(root.Q("storeSuits"), Upgrade.SuitStation);
            AddLine(root.Q("storeKitchen"), Upgrade.Kitchen);
            AddLine(root.Q("storePeriscope"), Upgrade.Periscope);
            AddLine(root.Q("storeSpeed"), Upgrade.Speed);
            SetFooter(root.Q<Label>("storeMessage"), root.Q<Button>("storeCloseButton"));
        }

        protected override void Forget() => shown = null;

        protected override void Refresh()
        {
            var inventory = Avatar.Inventory;
            var vessel = Crew.Vessel;
            var cogs = Crew.Trunk.Cogs;
            var carried = inventory.Items.CountCogs(inventory.Settings);
            var data = (Store.Money, cogs, carried, vessel.SpeedLevel, vessel.DepthLevel, vessel.Stations);
            if (shown == data)
            {
                return;
            }

            shown = data;
            storeMoney.text = StoreText.Money(Store.Money);
            storeCargo.text = StoreText.Cargo(cogs, cogs * inventory.Settings.Items[LootSettings.Cog].Value);
            storeCarried.text = StoreText.Carried(carried);
            SetVisible(storeCarried, carried > 0);
            sellButton.SetEnabled(cogs > 0);
            ShowLines((upgrade, level) => StoreText.Line(upgrade, level, vessel.Settings));
        }
    }
}
