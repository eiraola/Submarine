using UnityEngine;

namespace Submarine.Loot
{
    /// <summary>Un objeto del mundo dibujado en este equipo. Se reutiliza.</summary>
    public sealed class LootView : MonoBehaviour
    {
        [SerializeField] Renderer[] parts;
        [SerializeField] Material normal;
        [SerializeField] Material highlighted;

        public int Item { get; private set; }

        public void Show(LootEntry entry)
        {
            Item = entry.Stack.Item;
            transform.position = entry.Position;
            SetHighlighted(false);
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        public void SetHighlighted(bool isHighlighted)
        {
            foreach (var part in parts)
            {
                part.sharedMaterial = isHighlighted ? highlighted : normal;
            }
        }
    }
}
