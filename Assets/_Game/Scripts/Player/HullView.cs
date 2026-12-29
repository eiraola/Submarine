using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Desde fuera se dibuja el modelo exterior; desde a bordo, solo el casco y las salas con lo que contienen,
    /// para que el modelo no tape las ventanas. Por el periscopio, nada.
    /// </summary>
    public sealed class HullView : MonoBehaviour
    {
        [Tooltip("El modelo grande.")]
        [SerializeField] Transform exterior;

        [Tooltip("Paredes del casco, salas, averías, herramientas y panel de energía: por la popa asomarían.")]
        [SerializeField] Transform[] aboardOnly;

        Renderer[] exteriorParts, aboardParts;
        (bool isExteriorDrawn, bool isInteriorDrawn)? shown;

        /// <summary>Cada fotograma, desde <see cref="Crew"/>.</summary>
        public void Show(bool isExteriorDrawn, bool isInteriorDrawn)
        {
            if (shown == (isExteriorDrawn, isInteriorDrawn))
            {
                return;
            }

            shown = (isExteriorDrawn, isInteriorDrawn);
            exteriorParts ??= exterior.GetComponentsInChildren<Renderer>(true);
            aboardParts ??= FindAboardParts();

            // No se usa enabled: otros sistemas ya encienden y apagan piezas con él.
            SetDrawn(exteriorParts, isExteriorDrawn);
            SetDrawn(aboardParts, isInteriorDrawn);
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
