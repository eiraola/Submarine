using System;
using System.Collections.Generic;
using Submarine.Piloting;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// El panel de energía de la cabina: qué fila mira este jugador, la petición de cambio, que decide el anfitrión, y su efecto
    /// en los de a bordo. El reparto está en <see cref="Vessel"/>.
    /// </summary>
    public sealed class EnergyPanel : NetworkBehaviour
    {
        // Segundos. Cada cambio reinicia el plazo.
        const float ChangeTime = 2f;

        // Los tonos se deslizan, para no confundirlos con los pitidos del oxígeno.
        const int SampleRate = 44100;
        const float ToneTime = 0.09f;

        [SerializeField] Vessel vessel;
        [SerializeField] Crew crew;

        [Header("Pantalla, fuera de Interior: ese contenido se copia")]
        [Tooltip("Su centro. La cara visible mira hacia su -Z.")]
        [SerializeField] Transform screen;

        [Tooltip("Metros: ancho y alto. Los del UIDocument.")]
        [SerializeField] Vector2 screenSize = new Vector2(1.6f, 0.88f);

        [Tooltip("Metros. Distancia máxima de los ojos al punto mirado.")]
        [SerializeField, Min(0f)] float range = 2.5f;

        [Header("Sonido")]
        [SerializeField] AudioSource sound;
        [SerializeField, Range(0f, 1f)] float addVolume = 0.3f;
        [SerializeField, Range(0f, 1f)] float removeVolume = 0.4f;

        // Metros desde el centro de la pantalla. Vacío hasta que se dibuja.
        IReadOnlyList<Rect> rows = Array.Empty<Rect>();

        // Uno por sistema: 1 o -1, y hasta cuándo se enseña.
        int[] changes;
        float[] changeEnds;

        AudioClip addTone, removeTone;

        /// <summary>El sistema cuya fila mira este jugador. Null si no mira ninguna o no puede usarla.</summary>
        public EnergySystem? Aimed { get; private set; }

        /// <summary>El anfitrión no ha hecho el cambio. Solo para quien lo pidió.</summary>
        public event Action<EnergySystem, EnergyResult> Rejected;

        void Awake()
        {
            var count = vessel.Settings.EnergySystems.Count;
            changes = new int[count];
            changeEnds = new float[count];
            addTone = CreateTone("Poner energía", 520f, 780f);
            removeTone = CreateTone("Quitar energía", 320f, 210f);
        }

        public override void OnDestroy()
        {
            Destroy(addTone);
            Destroy(removeTone);
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                vessel.EnergyTrimmed += OnEnergyTrimmed;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                vessel.EnergyTrimmed -= OnEnergyTrimmed;
            }
        }

        /// <summary>1 si acaba de subir, -1 si acaba de bajar y 0 si hace rato que no cambia.</summary>
        public int ChangeOf(EnergySystem system)
        {
            return Time.unscaledTime < changeEnds[(int)system] ? changes[(int)system] : 0;
        }

        // Mirar

        /// <param name="systemRows">Una por sistema, en metros desde el centro de la pantalla.</param>
        public void SetRows(IReadOnlyList<Rect> systemRows) => rows = systemRows;

        /// <param name="eyes">En la copia de la cabina, igual que la mirada.</param>
        public void Aim(Vector3 eyes, Quaternion look)
        {
            var direction = vessel.transform.rotation * look * Vector3.forward;
            var row = WallAim.RowAt(ToScreen(eyes), screen.InverseTransformDirection(direction), range, rows);
            Aimed = row < 0 ? null : (EnergySystem)row;
        }

        public void ClearAim() => Aimed = null;

        Vector3 ToScreen(Vector3 cabinPosition) => screen.InverseTransformPoint(vessel.ToHull(cabinPosition));

        // Cambiar

        /// <summary>Pone o quita una unidad.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ChangeRpc(EnergySystem system, bool isAdding, RpcParams rpcParams = default)
        {
            var clientId = rpcParams.Receive.SenderClientId;
            if ((int)system >= vessel.Settings.EnergySystems.Count || !CanUse(clientId))
            {
                return;
            }

            var result = vessel.ChangeEnergy(system, isAdding);
            if (result == EnergyResult.Done)
            {
                ChangedRpc(system, isAdding);
            }
            else
            {
                RejectedRpc(system, result, RpcTarget.Single(clientId, RpcTargetUse.Temp));
            }
        }

        bool CanUse(ulong clientId)
        {
            var user = crew.FindAvatar(clientId);
            return user != null
                && user.IsAlive
                && user.IsAboard
                && vessel.FindSeat(clientId) == null
                && IsWithinReach(user.HostPosition + Vector3.up * Water.EyeHeight);
        }

        bool IsWithinReach(Vector3 eyes)
        {
            return WallAim.Distance(ToScreen(eyes), screenSize) <= range + vessel.Settings.LatencyMargin;
        }

        // El resalte y el sonido salen de aquí y no del reparto: así no los hay al entrar ni al cargar una partida.
        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        void ChangedRpc(EnergySystem system, bool isAdding)
        {
            ShowChange((int)system, isAdding ? 1 : -1);

            // Quien está en el agua, junto al casco, no lo oye.
            if (crew.IsViewAboard)
            {
                sound.PlayOneShot(isAdding ? addTone : removeTone, isAdding ? addVolume : removeVolume);
            }
        }

        void ShowChange(int system, int change)
        {
            changes[system] = change;
            changeEnds[system] = Time.unscaledTime + ChangeTime;
        }

        void OnEnergyTrimmed(EnergyAllocation before, EnergyAllocation after)
        {
            var mask = 0;
            for (var i = 0; i < changes.Length; i++)
            {
                if (after.UnitsOf((EnergySystem)i) < before.UnitsOf((EnergySystem)i))
                {
                    mask |= 1 << i;
                }
            }

            TrimmedRpc((byte)mask);
        }

        // Una avería. Sin sonido: ya suena el golpe.
        /// <param name="mask">Un bit por sistema recortado.</param>
        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        void TrimmedRpc(byte mask)
        {
            for (var i = 0; i < changes.Length; i++)
            {
                if ((mask & 1 << i) != 0)
                {
                    ShowChange(i, -1);
                }
            }
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void RejectedRpc(EnergySystem system, EnergyResult result, RpcParams rpcParams) => Rejected?.Invoke(system, result);

        // De un tono a otro. El volumen sube y baja para que no chasquee.
        static AudioClip CreateTone(string clipName, float fromFrequency, float toFrequency)
        {
            var samples = new float[(int)(SampleRate * ToneTime)];
            var phase = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var progress = (float)i / samples.Length;
                phase += 2f * Mathf.PI * Mathf.Lerp(fromFrequency, toFrequency, progress) / SampleRate;
                samples[i] = Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * progress);
            }

            var clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
