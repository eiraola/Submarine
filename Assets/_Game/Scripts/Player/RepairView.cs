using Submarine.Piloting;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Dibuja las herramientas en este equipo: en su hueco, en la mano de otro o ante la cámara. También su uso, las averías y
    /// sus sonidos. Fuera de Interior: ese contenido se copia.
    /// </summary>
    public sealed class RepairView : MonoBehaviour
    {
        [SerializeField] Crew crew;

        [Tooltip("Una por herramienta, en el orden de Tool.")]
        [SerializeField] Transform[] tools;

        [Tooltip("Una por sitio, en el orden de Hull.")]
        [SerializeField] FaultView[] faults;

        [Header("Mientras se usan, con su sonido en bucle: suena al mostrarlos")]
        [Tooltip("La nube del extintor.")]
        [SerializeField] AudioSource extinguisherUse;

        [Tooltip("La chispa del soldador.")]
        [SerializeField] AudioSource welderUse;

        [Tooltip("Vueltas por segundo.")]
        [SerializeField, Min(0f)] float useSpin = 1.5f;

        [Header("Golpe de martillo")]
        [Tooltip("Segundos.")]
        [SerializeField, Min(0.01f)] float blowTime = 0.25f;

        [Tooltip("Grados.")]
        [SerializeField] float blowAngle = 70f;

        [Header("Volumen")]
        [SerializeField, Range(0f, 1f)] float blowVolume = 0.6f;
        [SerializeField, Range(0f, 1f)] float wrongToolVolume = 0.6f;
        [SerializeField, Range(0f, 1f)] float closedVolume = 0.4f;

        [Header("La de quien pone la vista")]
        [Tooltip("Metros desde la cámara.")]
        [SerializeField] Vector3 viewOffset = new Vector3(0.26f, -0.14f, 0.6f);
        [SerializeField, Min(0.01f)] float viewScale = 0.45f;

        // Los de cada paso, en el orden de FaultStep.
        AudioClip[] stepLoops;
        AudioClip extinguisherLoop, welderLoop, blow, wrongTool, closed;

        float blowStart = float.NegativeInfinity;

        void Awake()
        {
            stepLoops = new[]
            {
                ProvisionalSounds.CreateFireLoop(), ProvisionalSounds.CreateDentLoop(), ProvisionalSounds.CreateLeakLoop()
            };
            foreach (var fault in faults)
            {
                fault.SetLoops(stepLoops);
            }

            extinguisherUse.clip = extinguisherLoop = ProvisionalSounds.CreateExtinguisherLoop();
            welderUse.clip = welderLoop = ProvisionalSounds.CreateWelderLoop();
            blow = ProvisionalSounds.CreateHammerBlow();
            wrongTool = ProvisionalSounds.CreateWrongTool();
            closed = ProvisionalSounds.CreateRepaired();
            crew.Repairs.Hammered += OnHammered;
            crew.Repairs.WrongToolUsed += OnWrongToolUsed;
            crew.Repairs.Closed += OnClosed;
        }

        void OnDestroy()
        {
            crew.Repairs.Hammered -= OnHammered;
            crew.Repairs.WrongToolUsed -= OnWrongToolUsed;
            crew.Repairs.Closed -= OnClosed;
            foreach (var loop in stepLoops)
            {
                Destroy(loop);
            }

            Destroy(extinguisherLoop);
            Destroy(welderLoop);
            Destroy(blow);
            Destroy(wrongTool);
            Destroy(closed);
        }

        void OnHammered(int site)
        {
            blowStart = Time.time;
            faults[site].Play(blow, blowVolume);
        }

        void OnWrongToolUsed(int site) => faults[site].Play(wrongTool, wrongToolVolume);

        void OnClosed(int site) => faults[site].Play(closed, closedVolume);

        /// <summary>Cada fotograma, desde <see cref="Crew"/>, con la cámara y los avatares ya colocados.</summary>
        /// <param name="watched">Quien pone la vista, o null.</param>
        public void Show(PlayerAvatar watched, Transform viewer)
        {
            for (var i = 0; i < tools.Length; i++)
            {
                tools[i].gameObject.SetActive(TryPlace(tools[i], (Tool)i, watched, viewer));
            }

            // Quien está en el agua, junto al casco, no los oye. Con la partida terminada, nadie.
            var isAudible = crew.IsViewAboard && crew.Match.Info.Phase != MatchPhase.Ended;
            ShowUse(Tool.Extinguisher, extinguisherUse, isAudible);
            ShowUse(Tool.Welder, welderUse, isAudible);
            SwingHammer();
            for (var i = 0; i < crew.Hull.FaultCount; i++)
            {
                faults[i].Show(crew.Hull.FaultAt(i), isAudible);
            }
        }

        void ShowUse(Tool tool, AudioSource use, bool isAudible)
        {
            use.mute = !isAudible;
            use.gameObject.SetActive(crew.Repairs.IsUsing(tool));
            use.transform.localRotation = Quaternion.Euler(360f * useSpin * Time.time, 0f, 0f);
        }

        // Sobre la herramienta ya colocada. En la mano o ante la cámara, la cabeza va hacia delante o hacia el centro.
        void SwingHammer()
        {
            var progress = (Time.time - blowStart) / blowTime;
            if (progress < 1f && crew.Repairs.HolderOf(Tool.Hammer) != Seat.Nobody)
            {
                tools[(int)Tool.Hammer].Rotate(0f, 0f, blowAngle * Mathf.Sin(Mathf.PI * progress));
            }
        }

        /// <returns>Falso si no se ve.</returns>
        bool TryPlace(Transform view, Tool tool, PlayerAvatar watched, Transform viewer)
        {
            var holderId = crew.Repairs.HolderOf(tool);
            if (holderId == Seat.Nobody)
            {
                Place(view, crew.Repairs.SlotOf(tool));
                return true;
            }

            // Quien acaba de entrar puede recibir la herramienta antes que a su portador.
            var holder = crew.FindAvatar(holderId);
            if (holder == null)
            {
                return false;
            }

            if (holder == watched)
            {
                view.SetPositionAndRotation(viewer.position + viewer.rotation * viewOffset, viewer.rotation);
                view.localScale = Vector3.one * viewScale;
            }
            else
            {
                Place(view, holder.Hand);
            }

            return true;
        }

        static void Place(Transform view, Transform place)
        {
            view.SetPositionAndRotation(place.position, place.rotation);
            view.localScale = Vector3.one;
        }
    }
}
