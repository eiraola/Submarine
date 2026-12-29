using UnityEngine;

namespace Submarine.Player
{
    public enum DiverPose
    {
        None,
        Standing,
        Walking,
        Running,
        Swimming,
        Floating,
        Seated
    }

    /// <summary>Anima el buzo de un jugador en este equipo, según dónde está y lo que se mueve. No envía nada por la red.</summary>
    public sealed class DiverAnimation : MonoBehaviour
    {
        // Segundos que tarda en pasar de una animación a otra.
        const float BlendTime = 0.2f;

        // Segundos en los que se suaviza la velocidad medida: los demás llegan por la red a saltos pequeños.
        const float VelocitySmoothing = 0.1f;

        // m/s. Más es un traslado o un empujón del casco, no andar ni nadar.
        const float MaxOwnSpeed = 12f;

        // m/s. Con menos, está quieto.
        const float MinSpeed = 0.4f;

        // m/s a los que sube o baja el dibujo al sentarse, levantarse o entrar en el agua.
        const float HeightSpeed = 2f;

        static readonly int Pace = Animator.StringToHash("Ritmo");

        // En el orden de DiverPose.
        static readonly int[] States =
        {
            0,
            Animator.StringToHash("Quieto"),
            Animator.StringToHash("Andar"),
            Animator.StringToHash("Correr"),
            Animator.StringToHash("Nadar"),
            Animator.StringToHash("Flotar"),
            Animator.StringToHash("Sentado")
        };

        [SerializeField] Animator animator;

        [Header("m/s a los que cada animación no patina")]
        [SerializeField, Min(0.1f)] float walkSpeed = 0.75f;
        [SerializeField, Min(0.1f)] float runSpeed = 2.3f;

        [Tooltip("m/s desde los que corre en vez de andar.")]
        [SerializeField, Min(0.1f)] float runFrom = 1.5f;

        [Header("Metros que se mueve el dibujo en vertical")]
        [Tooltip("A pie: el CharacterController flota sobre el suelo lo que mide su skinWidth.")]
        [SerializeField] float footOffset = -0.08f;

        [Tooltip("Sentado: el asiento pone los pies por debajo del suelo para bajar los ojos.")]
        [SerializeField] float seatOffset = 0.4f;

        DiverPose pose;
        Vector3 lastPosition, velocity;

        /// <summary>Cada fotograma mientras se dibuja: la velocidad sale de lo que se ha movido.</summary>
        /// <param name="position">A bordo, en la copia de la cabina: así no cuenta lo que se mueve el casco.</param>
        public void Show(Vector3 position, Vector3 forward, bool isSeated)
        {
            var isStarting = pose == DiverPose.None;
            velocity = isStarting ? Vector3.zero : Smooth(velocity, position - lastPosition, Time.deltaTime);
            lastPosition = position;

            var isInWater = Water.IsInWater(position);
            var speed = isInWater ? velocity.magnitude : new Vector2(velocity.x, velocity.z).magnitude;
            var next = ChoosePose(isSeated, isInWater, speed, runFrom);
            if (isStarting)
            {
                animator.Play(States[(int)next]);
            }
            else if (next != pose)
            {
                animator.CrossFadeInFixedTime(States[(int)next], BlendTime);
            }

            pose = next;

            // Hacia atrás, los mismos pasos al revés.
            var direction = Vector3.Dot(velocity, forward) < 0f ? -1f : 1f;
            animator.SetFloat(Pace, direction * speed / (next == DiverPose.Running ? runSpeed : walkSpeed));

            var height = isSeated ? seatOffset : isInWater ? 0f : footOffset;
            var step = isStarting ? float.PositiveInfinity : HeightSpeed * Time.deltaTime;
            transform.localPosition = Vector3.up * Mathf.MoveTowards(transform.localPosition.y, height, step);
        }

        /// <summary>Ha dejado de dibujarse: al volver, empieza sin transición.</summary>
        public void Stop() => pose = DiverPose.None;

        /// <summary>Un salto mayor que lo que alguien se mueve por sí mismo no cuenta.</summary>
        public static Vector3 Smooth(Vector3 velocity, Vector3 moved, float deltaTime)
        {
            if (deltaTime <= 0f || moved.magnitude > MaxOwnSpeed * deltaTime)
            {
                return velocity;
            }

            return Vector3.Lerp(velocity, moved / deltaTime, 1f - Mathf.Exp(-deltaTime / VelocitySmoothing));
        }

        public static DiverPose ChoosePose(bool isSeated, bool isInWater, float speed, float runFrom)
        {
            if (isSeated)
            {
                return DiverPose.Seated;
            }

            if (isInWater)
            {
                return speed < MinSpeed ? DiverPose.Floating : DiverPose.Swimming;
            }

            return speed < MinSpeed ? DiverPose.Standing
                : speed < runFrom ? DiverPose.Walking
                : DiverPose.Running;
        }
    }
}
