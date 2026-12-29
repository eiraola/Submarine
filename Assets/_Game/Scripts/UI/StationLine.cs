using UnityEngine.UIElements;

namespace Submarine.UI
{
    /// <summary>Una fila de StationLine.uxml: lo que se compra o se cocina, su precio y su botón.</summary>
    public sealed class StationLine
    {
        const string HiddenClass = "hidden";

        readonly Label title, effect, price, missing;
        readonly VisualElement cost;

        /// <param name="row">La fila, no sus hijos: los nombres se repiten en todas.</param>
        public StationLine(VisualElement row)
        {
            title = row.Q<Label>("lineName");
            effect = row.Q<Label>("lineValue");
            price = row.Q<Label>("linePrice");
            missing = row.Q<Label>("lineMissing");
            Button = row.Q<Button>("lineButton");
            cost = row.Q("lineCost");
        }

        public Button Button { get; }

        /// <summary>Una fila sin precio, con otra acción en el botón.</summary>
        public void HideCost(string action)
        {
            cost.AddToClassList(HiddenClass);
            Button.text = action;
        }

        public void Show(string name, string value, bool canPress)
        {
            title.text = name;
            effect.text = value;
            Button.SetEnabled(canPress);
        }

        /// <param name="price">Null si ya no se puede comprar más.</param>
        /// <param name="doneText">Lo que se lee entonces en lugar del precio.</param>
        public void Show(string name, string value, int? price, string doneText, int money)
        {
            title.text = name;
            effect.text = value;
            this.price.text = price.HasValue ? price.Value.ToString() : doneText;
            var lacking = price.GetValueOrDefault() - money;
            missing.text = StoreText.Missing(lacking);
            missing.EnableInClassList(HiddenClass, lacking <= 0);
            Button.EnableInClassList(HiddenClass, !price.HasValue);
            Button.SetEnabled(lacking <= 0);
        }
    }
}
