using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Un pez dibujado en este equipo. Se reutiliza.</summary>
    public sealed class FishView : MonoBehaviour
    {
        // Segundos que tarda en pasar de una animación a otra.
        const float BlendTime = 0.1f;

        // Segundos. El mordisco dura algo más y vuelve solo a nadar: empezado más tarde, se quedaría en su última postura.
        const float LatestBite = 1.2f;

        static readonly int Swim = Animator.StringToHash("Nadar");
        static readonly int Attack = Animator.StringToHash("Atacar");

        [SerializeField] Renderer body;
        [SerializeField] Animator animator;

        [Tooltip("El aviso. Vacío si la especie no avisa.")]
        [SerializeField] AudioSource voice;

        /// <summary>Una vez, al crearlo.</summary>
        public void Initialize(AudioClip warning)
        {
            if (voice != null)
            {
                voice.clip = warning;
            }
        }

        /// <param name="phase">De 0 a 1. Por dónde empieza la animación, para que un grupo no nade al unísono.</param>
        public void Show(float phase)
        {
            gameObject.SetActive(true);
            animator.Play(Swim, 0, phase);
        }

        public void Hide() => gameObject.SetActive(false);

        public void SetVisible(bool isVisible) => body.enabled = isVisible;

        public void SetAnimationSpeed(float speed) => animator.speed = speed;

        /// <summary>La animación y el sonido de un estado que acaba de empezar.</summary>
        /// <param name="elapsed">Segundos que lleva en él. Más de 0 si se ha recibido tarde.</param>
        public void ShowState(FishState state, float elapsed)
        {
            if (state == FishState.Charge)
            {
                if (elapsed < LatestBite)
                {
                    animator.CrossFadeInFixedTime(Attack, BlendTime, 0, elapsed);
                }
            }
            else if (animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Attack)
            {
                // Se ha parado antes de acabar el mordisco.
                animator.CrossFadeInFixedTime(Swim, BlendTime);
            }

            if (state == FishState.Warning && voice != null && elapsed < voice.clip.length)
            {
                voice.time = elapsed;
                voice.Play();
            }
        }
    }
}
