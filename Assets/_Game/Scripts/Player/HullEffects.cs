using Submarine.Piloting;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Lo que se nota en este equipo cuando el casco recibe un golpe o se destruye: sonido, sacudida y luces.</summary>
    public sealed class HullEffects : MonoBehaviour
    {
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Crew crew;

        [Header("Se apagan al destruirse")]
        [SerializeField] Light[] cabinLights;
        [SerializeField] Renderer doorLight;
        [SerializeField] Light headlight;

        [Tooltip("Luz tenue alrededor del casco, solo bajo el agua. No ilumina el casco, la cabina ni a los jugadores: van en otras capas de luz.")]
        [SerializeField] Light glow;

        [Tooltip("Sus ojos de buey y su faro brillan por el material.")]
        [SerializeField] Renderer exterior;

        [Header("Sonido")]
        [Tooltip("2D: a bordo, también la alarma, y el estruendo en todas partes.")]
        [SerializeField] AudioSource nearSound;

        [Tooltip("3D: el golpe, para quien no está a bordo.")]
        [SerializeField] AudioSource farSound;

        [Tooltip("Del golpe más leve. El más fuerte suena a 1.")]
        [SerializeField, Range(0f, 1f)] float minHitVolume = 0.3f;
        [SerializeField, Range(0f, 1f)] float alarmVolume = 0.4f;

        [Tooltip("Del crujido al acercarse al límite de profundidad.")]
        [SerializeField, Range(0f, 1f)] float creakVolume = 0.8f;

        [Header("Sacudida")]
        [Tooltip("Vida perdida desde la que el sonido y la sacudida ya no crecen.")]
        [SerializeField, Min(1f)] float strongestLoss = 40f;

        [Tooltip("Grados, del golpe más leve al más fuerte.")]
        [SerializeField] Vector2 shakeAngles = new Vector2(0.3f, 1.5f);

        [Tooltip("Segundos.")]
        [SerializeField, Min(0.01f)] float shakeTime = 0.3f;

        [Tooltip("Vaivenes por segundo.")]
        [SerializeField, Min(0f)] float shakeFrequency = 15f;

        AudioClip hit, dullHit, explosion, alarm, creak;

        // Grados al empezar, y cuándo.
        float shakeAngle, shakeStart = float.NegativeInfinity;
        bool isDark;

        void Awake()
        {
            hit = ProvisionalSounds.CreateHit();
            dullHit = ProvisionalSounds.CreateDullHit();
            explosion = ProvisionalSounds.CreateExplosion();
            alarm = ProvisionalSounds.CreateCriticalAlarm();
            creak = ProvisionalSounds.CreatePressureCreak();
            crew.Hull.Struck += OnStruck;
            crew.Hull.LimitNeared += OnLimitNeared;
        }

        void OnDestroy()
        {
            crew.Hull.Struck -= OnStruck;
            crew.Hull.LimitNeared -= OnLimitNeared;
            Destroy(hit);
            Destroy(dullHit);
            Destroy(explosion);
            Destroy(alarm);
            Destroy(creak);
        }

        void OnStruck(float loss)
        {
            var strength = Mathf.Clamp01(loss / strongestLoss);
            var volume = Mathf.Lerp(minHitVolume, 1f, strength);
            if (crew.IsViewAboard)
            {
                nearSound.PlayOneShot(hit, volume);
            }
            else
            {
                farSound.PlayOneShot(dullHit, volume);
            }

            StartShake(Mathf.Lerp(shakeAngles.x, shakeAngles.y, strength));
        }

        void OnLimitNeared()
        {
            if (crew.IsViewAboard)
            {
                nearSound.PlayOneShot(creak, creakVolume);
            }
        }

        /// <summary>El casco acaba de llegar a crítico. Solo se oye a bordo.</summary>
        public void PlayCriticalAlarm()
        {
            if (crew.IsViewAboard)
            {
                nearSound.PlayOneShot(alarm, alarmVolume);
            }
        }

        // Si aún dura la anterior, se queda la mayor.
        void StartShake(float angle)
        {
            shakeAngle = Mathf.Max(angle, RemainingAngle);
            shakeStart = Time.time;
        }

        float RemainingAngle => shakeAngle * Mathf.Clamp01(1f - (Time.time - shakeStart) / shakeTime);

        /// <summary>Cada fotograma, desde <see cref="Crew"/>: la sacudida va sobre la cámara ya colocada.</summary>
        /// <returns>El giro que hay que sumar a la cámara de quien está a bordo.</returns>
        public Quaternion Shake()
        {
            var angle = RemainingAngle;
            if (angle == 0f)
            {
                return Quaternion.identity;
            }

            var phase = 2f * Mathf.PI * shakeFrequency * (Time.time - shakeStart);
            return Quaternion.Euler(angle * Mathf.Cos(phase), 0f, angle * Mathf.Sin(phase));
        }

        /// <summary>Cada fotograma, desde <see cref="Crew"/>. Por estado y no por aviso: quien entra después también lo ve a oscuras.</summary>
        public void ShowLights()
        {
            var isDestroyed = crew.Match.Info.IsDestroyed;

            // Desde fuera no: sin sombras, atravesaría el casco.
            foreach (var cabinLight in cabinLights)
            {
                cabinLight.enabled = !isDestroyed && crew.IsInteriorDrawn;
            }

            glow.enabled = !isDestroyed && crew.Vessel.Depth > 0f;
            if (isDestroyed == isDark)
            {
                return;
            }

            isDark = isDestroyed;
            doorLight.enabled = !isDark;
            headlight.enabled = !isDark;

            // Vacío, devuelve el brillo del material.
            var brightness = new MaterialPropertyBlock();
            if (isDark)
            {
                brightness.SetColor(EmissionColor, Color.black);
            }

            exterior.SetPropertyBlock(brightness);

            // Quien entra con la partida terminada no lo oye.
            if (crew.Match.IsDestructing)
            {
                nearSound.PlayOneShot(explosion);
                StartShake(shakeAngles.y);
            }
        }
    }
}
