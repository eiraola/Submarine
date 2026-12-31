using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>
    /// El radar: dirección, barrido y contactos. La dirección la lleva el equipo del operador, para que responda
    /// sin retraso; el barrido y lo que detecta los decide el anfitrión, con <see cref="RadarRules"/>.
    /// </summary>
    public sealed class Radar : NetworkBehaviour
    {
        const float DirectionInterval = 0.05f;

        // Listo desde el principio.
        static readonly RadarSweep NoSweep = new RadarSweep { StartTime = double.MinValue };

        [SerializeField] RadarSettings settings;
        [SerializeField] Vessel vessel;

        readonly NetworkVariable<float> sharedDirection = new NetworkVariable<float>();
        readonly NetworkVariable<RadarSweep> sweep = new NetworkVariable<RadarSweep>(NoSweep);
        NetworkList<RadarContact> contacts;

        IReadOnlyList<RadarTarget> targets = Array.Empty<RadarTarget>();

        // Solo en el equipo del operador.
        float ownDirection, nextDirectionTime;

        public RadarSettings Settings => settings;
        public Seat Seat => vessel.RadarSeat;

        /// <summary>Todo lo detectable, en el orden de <see cref="RadarContact.Id"/>. Vacío hasta que hay mapa.</summary>
        public IReadOnlyList<RadarTarget> Targets => targets;

        public event Action TargetsChanged;

        /// <summary>Grados respecto a la proa, de 0 a 360. Positivo a la derecha.</summary>
        public float Direction => IsSpawned && Seat.OccupantId == NetworkManager.LocalClientId
            ? ownDirection
            : sharedDirection.Value;

        public RadarSweep Sweep => sweep.Value;

        /// <summary>De 0 a 1, según su energía. En 0 no barre.</summary>
        public float Power => vessel.PowerOf(EnergySystem.Radar);

        /// <summary>Metros. Alcance horizontal del próximo barrido.</summary>
        public float Range => settings.Range * Power;

        /// <summary>Incluye los caducados, hasta el siguiente barrido.</summary>
        public int ContactCount => contacts.Count;

        public RadarContact GetContact(int index) => contacts[index];

        void Awake() => contacts = new NetworkList<RadarContact>();

        /// <summary>En cada equipo, con cada fosa que se carga. En el mismo orden en todos.</summary>
        public void SetTargets(IReadOnlyList<RadarTarget> newTargets)
        {
            targets = newTargets;

            // Los que había son de la fosa anterior. Antes de la sesión no hay ninguno.
            if (IsSpawned && IsServer)
            {
                contacts.Clear();
            }

            TargetsChanged?.Invoke();
        }

        // Equipo del operador

        /// <summary>Al sentarse, sigue desde donde lo dejó el anterior.</summary>
        public void TakeControls() => ownDirection = sharedDirection.Value;

        /// <summary>Cada fotograma mientras está sentado.</summary>
        /// <param name="control">Solo cuenta el signo. Positivo, a la derecha.</param>
        public void Turn(float control)
        {
            if (control != 0f)
            {
                var change = Mathf.Sign(control) * settings.TurnSpeed * Time.deltaTime;
                ownDirection = Mathf.Repeat(ownDirection + change, 360f);
            }

            if (Time.unscaledTime >= nextDirectionTime)
            {
                nextDirectionTime = Time.unscaledTime + DirectionInterval;
                SendDirectionRpc(ownDirection);
            }
        }

        /// <summary>Si aún se está recargando o no tiene energía, no hace nada.</summary>
        public void RequestSweep() => SweepRpc(ownDirection);

        // Anfitrión

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        void SendDirectionRpc(float direction, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == Seat.OccupantId
                && RadarRules.TryNormalizeDirection(direction, out var normalized))
            {
                sharedDirection.Value = normalized;
            }
        }

        /// <param name="direction">La que veía el operador, para que el resultado coincida con su cono.</param>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void SweepRpc(float direction, RpcParams rpcParams = default)
        {
            var now = NetworkManager.ServerTime.Time;
            var isReady = now - Sweep.StartTime >= settings.SweepTime + settings.RechargeTime;
            if (rpcParams.Receive.SenderClientId != Seat.OccupantId
                || !isReady
                || !RadarRules.TryNormalizeDirection(direction, out var normalized))
            {
                return;
            }

            // Sin energía no se escribe el barrido: así tampoco gasta la espera.
            var power = Power;
            if (power == 0f)
            {
                return;
            }

            sweep.Value = new RadarSweep { StartTime = now, Direction = normalized, Power = power };
            RemoveExpired(now);
            Detect(normalized, power, now);
        }

        void RemoveExpired(double now)
        {
            for (var i = contacts.Count - 1; i >= 0; i--)
            {
                if (RadarRules.Opacity(now - contacts[i].DetectedAt, settings) == 0f)
                {
                    contacts.RemoveAt(i);
                }
            }
        }

        void Detect(float direction, float power, double now)
        {
            // El Transform va interpolado: la profundidad buena es la del submarino.
            for (var i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                var position = target.Position;
                if (RadarRules.IsDetected(vessel.OffsetTo(position), vessel.Depth, SeaLevel.DepthOf(position), direction, power, settings))
                {
                    SetContact(new RadarContact
                    {
                        Id = (byte)i,
                        Shape = target.Shape,
                        Position = position,
                        DetectedAt = now
                    });
                }
            }
        }

        // Volver a detectarlo reinicia su tiempo, sin duplicarlo.
        void SetContact(RadarContact contact)
        {
            for (var i = 0; i < contacts.Count; i++)
            {
                if (contacts[i].Id == contact.Id)
                {
                    contacts[i] = contact;
                    return;
                }
            }

            contacts.Add(contact);
        }

        /// <summary>Solo en el anfitrión, para una partida nueva: hacia la proa, listo y sin contactos.</summary>
        public void ResetRadar()
        {
            sharedDirection.Value = 0f;
            sweep.Value = NoSweep;
            contacts.Clear();
        }
    }
}
