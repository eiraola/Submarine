using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Desde fuera se dibuja el modelo exterior; desde a bordo, solo el casco y el interior de la cabina,
    /// para que el modelo no tape las ventanas.
    /// </summary>
    public sealed class HullView : MonoBehaviour
    {
        [Tooltip("El modelo grande.")]
        [SerializeField] Transform exterior;

        [Tooltip("Paredes del casco y cabina, que el modelo tapa.")]
        [SerializeField] Transform[] aboardOnly;

        Renderer[] exteriorParts, aboardParts;
        bool? wasAboard;

        /// <summary>Cada fotograma, desde <see cref="Crew"/>.</summary>
        public void Show(bool isAboard)
        {
            if (isAboard == wasAboard)
            {
                return;
            }

            wasAboard = isAboard;
            exteriorParts ??= exterior.GetComponentsInChildren<Renderer>(true);
            aboardParts ??= FindAboardParts();

            // No se usa enabled: otros sistemas ya encienden y apagan piezas con él.
            SetDrawn(exteriorParts, !isAboard);
            SetDrawn(aboardParts, isAboard);
        }

        Renderer[] FindAboardParts()
        {
            var parts = new System.Collections.Generic.List<Renderer>();
            foreach (var root in aboardOnly)
            {
                parts.AddRange(root.GetComponentsInChildren<Renderer>(true));
            }

            return parts.ToArray();
        }

        static void SetDrawn(Renderer[] parts, bool isDrawn)
        {
            foreach (var part in parts)
            {
                part.forceRenderingOff = !isDrawn;
            }
        }
    }
}
