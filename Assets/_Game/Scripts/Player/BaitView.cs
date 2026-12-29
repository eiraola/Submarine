using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Un cebo dibujado en este equipo. Se reutiliza.</summary>
    public sealed class BaitView : MonoBehaviour
    {
        [Tooltip("Lo que parpadea: el brillo y la luz.")]
        [SerializeField] GameObject glow;

        public void Show(Vector3 position, bool isLit)
        {
            transform.position = position;
            glow.SetActive(isLit);
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
