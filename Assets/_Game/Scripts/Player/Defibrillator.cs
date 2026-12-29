using Submarine.Piloting;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Reanima a quien está tendido en el suelo de la enfermería. Lo reserva quien empieza, y el anfitrión cuenta el tiempo.
    /// </summary>
    public sealed class Defibrillator : NetworkBehaviour
    {
        // Metros. De la raíz de un cuerpo tendido en la cabina a los pies de quien aparece de pie.
        const float StandingHeight = 0.55f;

        // Parte del final en la que salta la chispa.
        const float SparkShare = 0.1f;
        const float JumpHeight = 0.25f;

        // Metros a cada lado del centro del cuerpo y del aparato donde va cada cable.
        const float CableSpread = 0.2f;

        // El zumbido: ondas enteras en un segundo, para que no se note la repetición. Al final suena el doble de agudo.
        const int SampleRate = 44100;
        const float HumFrequency = 110f;
        const float SparkSoundTime = 0.25f;

        [SerializeField] Vessel vessel;
        [SerializeField] Crew crew;
        [SerializeField] Passages passages;
        [SerializeField] DiverSettings settings;

        [Header("Efectos, fuera de Interior: ese contenido se copia")]
        [Tooltip("Donde se enganchan los cables.")]
        [SerializeField] Transform device;

        [Tooltip("Se ven mientras se usa. De cuatro puntos.")]
        [SerializeField] LineRenderer cables;
        [SerializeField] AudioSource hum;

        [Tooltip("La luz y su sonido, en el mismo objeto.")]
        [SerializeField] AudioSource spark;

        readonly NetworkVariable<DefibrillatorUse> use = new NetworkVariable<DefibrillatorUse>(DefibrillatorUse.Free);

        public bool IsInUse => IsSpawned && use.Value.UserId != Seat.Nobody;

        /// <summary>De 0 a 1.</summary>
        public float Progress => IsInUse
            ? Mathf.Clamp01((float)(NetworkManager.ServerTime.Time - use.Value.StartTime) / settings.ReviveTime)
            : 0f;

        public bool IsUsedBy(ulong clientId) => IsInUse && use.Value.UserId == clientId;

        /// <summary>Tendido en la enfermería y con su dueño conectado.</summary>
        public bool CanRevive(BodyEntry body)
        {
            return !body.IsCarried
                && Vessel.IsInCabin(body.Position)
                && vessel.Settings.RoomAt(body.Position.z) == Room.Infirmary
                && crew.FindAvatar(body.OwnerId) != null;
        }

        void Awake()
        {
            hum.clip = CreateHum();
            spark.clip = CreateSparkSound();
        }

        public override void OnDestroy()
        {
            Destroy(hum.clip);
            Destroy(spark.clip);
            base.OnDestroy();
        }

        // Órdenes al anfitrión

        /// <summary>No hace nada si ya lo usa alguien.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void StartRpc(ushort bodyId, RpcParams rpcParams = default)
        {
            var userId = rpcParams.Receive.SenderClientId;
            if (!IsInUse && TryFindPatient(userId, bodyId, out _, out _))
            {
                use.Value = new DefibrillatorUse { UserId = userId, BodyId = bodyId, StartTime = NetworkManager.ServerTime.Time };
            }
        }

        /// <summary>Solo cuenta la de quien lo usa.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void StopRpc(RpcParams rpcParams = default)
        {
            if (IsUsedBy(rpcParams.Receive.SenderClientId))
            {
                use.Value = DefibrillatorUse.Free;
            }
        }

        // En cada paso: así una muerte, una desconexión o el fin de la inmersión lo cancelan sin avisar aquí.
        void FixedUpdate()
        {
            if (!IsSpawned || !IsServer || !IsInUse)
            {
                return;
            }

            if (!TryFindPatient(use.Value.UserId, use.Value.BodyId, out var body, out var patient))
            {
                use.Value = DefibrillatorUse.Free;
            }
            else if (Progress >= 1f)
            {
                Revive(body, patient);
                use.Value = DefibrillatorUse.Free;
            }
        }

        /// <returns>Falso si esta persona no puede reanimar ahora ese cuerpo.</returns>
        bool TryFindPatient(ulong userId, ushort bodyId, out BodyEntry body, out PlayerAvatar patient)
        {
            patient = null;
            if (!crew.Bodies.TryFind(bodyId, out body) || !CanRevive(body))
            {
                return false;
            }

            var user = crew.FindAvatar(userId);
            patient = crew.FindAvatar(body.OwnerId);
            return user != null && user.IsAlive && user.IsAboard && user.Inventory.IsWithinReach(body.Center);
        }

        void Revive(BodyEntry body, PlayerAvatar patient)
        {
            var feet = body.Position + Vector3.up * StandingHeight;
            if (crew.IsTaken(feet, Passages.PlayerClearance))
            {
                feet = passages.FindCabinPoint(patient.OwnerClientId);
            }

            crew.Bodies.Remove(body.Id);
            crew.Match.ReviveAboard(patient, feet);
            crew.Notices.Announce(new CrewNotice
            {
                Kind = CrewNoticeKind.Revived,
                PlayerName = crew.FindAvatar(use.Value.UserId).PlayerName,
                OtherName = body.Name
            });
        }

        // Efectos, en todos los equipos

        /// <summary>Metros que la descarga levanta este cuerpo.</summary>
        public float JumpOf(ushort bodyId)
        {
            return IsInUse && use.Value.BodyId == bodyId ? JumpHeight * Mathf.Sin(Mathf.PI * SparkProgress) : 0f;
        }

        // De 0 a 1 en la parte final.
        float SparkProgress => Mathf.Clamp01((Progress - 1f + SparkShare) / SparkShare);

        // Cada fotograma: el casco se mueve y el zumbido sube.
        void LateUpdate()
        {
            // Al terminar puede llegar antes la lista sin el cuerpo que el aparato libre.
            BodyEntry body = default;
            var isVisible = IsInUse && crew.Bodies.TryFind(use.Value.BodyId, out body);
            cables.gameObject.SetActive(isVisible);
            spark.gameObject.SetActive(isVisible && SparkProgress > 0f);
            if (!isVisible)
            {
                return;
            }

            var center = vessel.ToHull(body.Center);
            var side = vessel.transform.forward * CableSpread;
            cables.SetPosition(0, device.position + side);
            cables.SetPosition(1, center + side);
            cables.SetPosition(2, center - side);
            cables.SetPosition(3, device.position - side);
            hum.pitch = 1f + Progress;
            spark.transform.position = center;
        }

        static AudioClip CreateHum()
        {
            var samples = new float[SampleRate];
            for (var i = 0; i < samples.Length; i++)
            {
                var angle = 2f * Mathf.PI * HumFrequency * i / SampleRate;
                samples[i] = 0.3f * Mathf.Sin(angle) + 0.15f * Mathf.Sin(2f * angle);
            }

            return CreateClip("Zumbido", samples);
        }

        // Ruido que se apaga.
        static AudioClip CreateSparkSound()
        {
            var samples = new float[(int)(SampleRate * SparkSoundTime)];
            for (var i = 0; i < samples.Length; i++)
            {
                var left = 1f - (float)i / samples.Length;
                samples[i] = Random.Range(-0.6f, 0.6f) * left * left;
            }

            return CreateClip("Chispazo", samples);
        }

        static AudioClip CreateClip(string clipName, float[] samples)
        {
            var clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
