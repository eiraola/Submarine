using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Un arpón en vuelo dibujado en este equipo. Su raíz es la punta y avanza hacia +Z. Se reutiliza.</summary>
    public sealed class HarpoonView : MonoBehaviour
    {
        [Tooltip("Metros que tarda en llegar a su línea: sale del arpón de la mano, y el disparo, de los ojos.")]
        [SerializeField, Min(0.1f)] float mergeDistance = 6f;

        Vector3 origin, direction, fromLine;

        /// <param name="gun">El arpón de la mano de quien dispara.</param>
        public void Show(Vector3 origin, Vector3 direction, Vector3 gun)
        {
            this.origin = origin;
            this.direction = direction;
            fromLine = gun - origin;
            transform.rotation = Quaternion.LookRotation(direction);
            MoveTo(0f);
            gameObject.SetActive(true);
        }

        /// <param name="travelled">Metros recorridos en su línea.</param>
        public void MoveTo(float travelled)
        {
            transform.position = origin + direction * travelled + fromLine * Mathf.Clamp01(1f - travelled / mergeDistance);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
