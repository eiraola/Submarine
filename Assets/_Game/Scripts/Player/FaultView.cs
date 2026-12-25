using Submarine.Piloting;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Una avería en su sitio: la forma y el sonido de su paso pendiente. El progreso se ve en la forma.</summary>
    public sealed class FaultView : MonoBehaviour
    {
        const float MinFlame = 1f / 3f;
        const float FlameWave = 0.15f;
        const float MinJet = 0.2f;

        // Grados.
        const float JetWave = 1.5f;

        [Tooltip("La forma de cada paso, en el orden de FaultStep, con su sonido en bucle: suena al mostrarla.")]
        [SerializeField] AudioSource[] steps;

        [Tooltip("Martillazos, golpe tonto y avería reparada.")]
        [SerializeField] AudioSource effects;

        [Header("Lo que cambia con el progreso")]
        [Tooltip("Crecen hacia su Y, desde su base.")]
        [SerializeField] Transform[] flames;

        [Tooltip("Su fondo es Z.")]
        [SerializeField] Transform dent;

        [Tooltip("El cordón que tapa la grieta, a lo largo de X.")]
        [SerializeField] Transform bead;

        [Tooltip("Salen hacia su Y.")]
        [SerializeField] Transform[] jets;

        [Header("Vaivenes por segundo")]
        [Tooltip("Menos de 3: más deprisa sería un parpadeo.")]
        [SerializeField, Range(0f, 2.9f)] float flameFrequency = 1.8f;
        [SerializeField, Min(0f)] float jetFrequency = 9f;

        Vector3 flameScale;
        Quaternion[] jetRotations;

        void Awake()
        {
            flameScale = flames[0].localScale;
            jetRotations = new Quaternion[jets.Length];
            for (var i = 0; i < jets.Length; i++)
            {
                jetRotations[i] = jets[i].localRotation;
            }
        }

        /// <param name="loops">Uno por paso.</param>
        public void SetLoops(AudioClip[] loops)
        {
            for (var i = 0; i < steps.Length; i++)
            {
                steps[i].clip = loops[i];
            }
        }

        /// <summary>Cada fotograma: se mueve.</summary>
        public void Show(Fault fault, bool isAudible)
        {
            for (var i = 0; i < steps.Length; i++)
            {
                steps[i].mute = !isAudible;
                steps[i].gameObject.SetActive(fault.IsOpen && i == (int)fault.Step);
            }

            effects.mute = !isAudible;
            if (!fault.IsOpen)
            {
                return;
            }

            switch (fault.Step)
            {
                case FaultStep.Fire:
                    ShowFlames(fault.Progress);
                    break;
                case FaultStep.Dent:
                    dent.localScale = new Vector3(1f, 1f, 1f - fault.Progress);
                    break;
                case FaultStep.Leak:
                    ShowLeak(fault.Progress);
                    break;
            }
        }

        void ShowFlames(float progress)
        {
            var size = Mathf.Lerp(1f, MinFlame, progress);
            for (var i = 0; i < flames.Length; i++)
            {
                var wave = 1f + FlameWave * Wave(flameFrequency, i);
                flames[i].localScale = Vector3.Scale(flameScale, new Vector3(size, size * wave, size));
            }
        }

        void ShowLeak(float progress)
        {
            // A cero se vería su canto.
            bead.gameObject.SetActive(progress > 0f);
            bead.localScale = new Vector3(progress, 1f, 1f);
            var length = Mathf.Lerp(1f, MinJet, progress);
            for (var i = 0; i < jets.Length; i++)
            {
                jets[i].localScale = new Vector3(1f, length, 1f);
                jets[i].localRotation = jetRotations[i] * Quaternion.Euler(JetWave * Wave(jetFrequency, i), 0f, 0f);
            }
        }

        // Cada uno a su aire.
        static float Wave(float frequency, int index) => Mathf.Sin(2f * Mathf.PI * (frequency * Time.time + index / 3f));

        public void Play(AudioClip clip, float volume) => effects.PlayOneShot(clip, volume);
    }
}
