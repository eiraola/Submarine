using Submarine.Piloting;
using UnityEngine;
using UnityEngine.UIElements;

namespace Submarine.UI
{
    /// <summary>La vida del casco en una pantalla: su valor, su barra y lo perdido hace un momento.</summary>
    public sealed class HullReadout
    {
        const string HiddenClass = "hidden";
        const string CriticalClass = "warning--critical";

        // Segundos. Otro golpe reinicia el plazo.
        const float LostTime = 2f;

        // Ningún valor real: aún no hay con qué comparar.
        const int NotShown = int.MinValue;

        readonly Label value, lost;
        readonly VisualElement fill;

        int shownLife = NotShown, lostLife;
        float lostEnd;

        public HullReadout(Label value, VisualElement fill, Label lost)
        {
            this.value = value;
            this.fill = fill;
            this.lost = lost;
        }

        /// <summary>Lo perdido sale de comparar los números que se leen, para que cuadre con ellos.</summary>
        /// <returns>Cierto si acaba de bajar a crítico sin destruirse. Con el primer dato, nunca.</returns>
        public bool Refresh(Hull hull)
        {
            var life = ExpeditionHudText.RoundUp(hull.Life);
            var hasCrossed = false;
            if (life != shownLife)
            {
                var critical = hull.Settings.CriticalHull;
                hasCrossed = shownLife > critical && life <= critical && life > 0;
                ShowLost(life);
                Write(life, Mathf.RoundToInt(hull.Settings.MaxHull), life <= critical);
                shownLife = life;
            }

            lost.EnableInClassList(HiddenClass, Time.unscaledTime >= lostEnd);
            return hasCrossed;
        }

        void Write(int life, int maxLife, bool isCritical)
        {
            value.text = RepairText.Hull(life, maxLife, isCritical);
            value.EnableInClassList(CriticalClass, isCritical);
            fill.style.width = Length.Percent(100f * life / maxLife);
        }

        void ShowLost(int life)
        {
            // El primer dato, mayor que NotShown, o el casco arreglado: no hay golpe que enseñar.
            if (life > shownLife)
            {
                lostEnd = 0f;
                return;
            }

            var isShowing = Time.unscaledTime < lostEnd;
            lostLife = shownLife - life + (isShowing ? lostLife : 0);
            lost.text = RepairText.Lost(lostLife);
            lostEnd = Time.unscaledTime + LostTime;
        }

        /// <summary>El siguiente dato vuelve a ser el primero.</summary>
        public void Forget()
        {
            shownLife = NotShown;
            lostEnd = 0f;
        }
    }
}
