using Submarine.Player;
using UnityEngine.UIElements;

namespace Submarine.UI
{
    /// <summary>Rellena suitScreen y pide las mejoras del traje de este jugador.</summary>
    public sealed class SuitPanel : StationPanel
    {
        Label suitMoney;

        // Lo que hay escrito, para no crear otro texto si no cambia. Null: nada todavía.
        (int money, SuitLevels levels)? shown;

        protected override OpenPanel Panel => OpenPanel.Suits;
        protected override string ClosedText => SuitText.Closed;

        protected override void FindElements(VisualElement root)
        {
            suitMoney = root.Q<Label>("suitMoney");
            AddLine(root.Q("suitCargo"), Upgrade.Cargo);
            AddLine(root.Q("suitOxygen"), Upgrade.Oxygen);
            AddLine(root.Q("suitFins"), Upgrade.Fins);
            AddLine(root.Q("suitArmor"), Upgrade.Armor);
            AddLine(root.Q("suitHarpoonWait"), Upgrade.HarpoonWait);
            AddLine(root.Q("suitHarpoonSpeed"), Upgrade.HarpoonSpeed);
            SetFooter(root.Q<Label>("suitMessage"), root.Q<Button>("suitCloseButton"));
        }

        protected override void Forget() => shown = null;

        protected override void Refresh()
        {
            var suit = Avatar.Suit;
            var data = (Store.Money, suit.Levels);
            if (shown.HasValue && shown.Value.Equals(data))
            {
                return;
            }

            shown = data;
            suitMoney.text = SuitText.Money(Store.Money);
            ShowLines((upgrade, level) => SuitText.Line(upgrade, level, suit.Settings));
        }
    }
}
