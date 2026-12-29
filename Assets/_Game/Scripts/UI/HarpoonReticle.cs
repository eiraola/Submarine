using UnityEngine;
using UnityEngine.UIElements;

namespace Submarine.UI
{
    /// <summary>La mira del arpón, con el aro que se rellena durante la espera.</summary>
    public sealed class HarpoonReticle
    {
        const string HiddenClass = "hidden";

        // Píxeles a escala 1080. El oscuro asoma a los dos lados del claro.
        const float DarkWidth = 8f;
        const float LightWidth = 4f;

        // Grados. Desde arriba y a derechas.
        const float Top = -90f;

        readonly VisualElement reticle, ring;

        // De 0 a 1.
        float charge = 1f;

        public HarpoonReticle(VisualElement reticle, VisualElement ring)
        {
            this.reticle = reticle;
            this.ring = ring;
            ring.generateVisualContent += Draw;
        }

        /// <returns>Cierto si acaba de quedar listo a la vista.</returns>
        public bool Show(float newCharge)
        {
            var isReady = newCharge >= 1f && charge < 1f && !reticle.ClassListContains(HiddenClass);
            reticle.RemoveFromClassList(HiddenClass);
            if (newCharge != charge)
            {
                charge = newCharge;
                ring.MarkDirtyRepaint();
            }

            return isReady;
        }

        public void Hide() => reticle.AddToClassList(HiddenClass);

        void Draw(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            var center = ring.contentRect.center;
            var radius = (ring.contentRect.width - DarkWidth) / 2f;

            // El borde oscuro no tiene ancho: solo trae su color del USS.
            DrawArc(painter, center, radius, 1f, DarkWidth, ring.resolvedStyle.borderTopColor);
            DrawArc(painter, center, radius, charge, LightWidth, ring.resolvedStyle.color);
        }

        static void DrawArc(Painter2D painter, Vector2 center, float radius, float share, float width, Color color)
        {
            painter.lineWidth = width;
            painter.strokeColor = color;
            painter.BeginPath();
            painter.Arc(center, radius, Top, Top + 360f * share);
            painter.Stroke();
        }
    }
}
