using UnityEngine;

namespace Submarine.Loot
{
    /// <summary>Un objeto del mundo dibujado en este equipo. Se reutiliza.</summary>
    public sealed class LootView : MonoBehaviour
    {
        [SerializeField] Renderer[] parts;
        [SerializeField] Material normal;
        [SerializeField] Material highlighted;

        /// <summary>El objeto que dibuja ahora. 0 si está guardado.</summary>
        public ushort Id { get; private set; }
        public int Item { get; private set; }

        public void Show(LootEntry entry)
        {
            Id = entry.Id;
            Item = entry.Stack.Item;
            transform.position = entry.Position;
            SetHighlighted(false);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            Id = 0;
            gameObject.SetActive(false);
        }

        public void SetHighlighted(bool isHighlighted)
        {
            foreach (var part in parts)
            {
                part.sharedMaterial = isHighlighted ? highlighted : normal;
            }
        }
    }
}
