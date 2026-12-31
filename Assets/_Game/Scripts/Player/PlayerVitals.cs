using System;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Vida y oxígeno. Los lleva el anfitrión; el oxígeno solo lo ve también su dueño.</summary>
    public sealed class PlayerVitals : NetworkBehaviour
    {
        // Segundos entre envíos mientras baja.
        const float ShareInterval = 1f;

        [SerializeField] PlayerAvatar avatar;
        [SerializeField] PlayerSuit suit;
        [SerializeField] DiverSettings settings;

        readonly NetworkVariable<LifeState> life = new NetworkVariable<LifeState>();
        readonly NetworkVariable<float> oxygen = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Owner);
        readonly NetworkVariable<bool> wasKilledByShark = new NetworkVariable<bool>();

        // La cuenta exacta, solo en el anfitrión.
        float exactOxygen, nextShareTime, protectionEnd;

        // En este equipo, en tiempo real.
        float deathScreenEnd;

        /// <summary>Ha recibido un golpe y sigue vivo. Solo en el equipo de su dueño.</summary>
        public event Action Struck;

        public LifeState Life => life.Value;
        public bool IsAlive => life.Value == LifeState.Alive;

        /// <summary>Acaba de morir: aún no ve nada. Quien vuelve ya muerto no pasa por aquí.</summary>
        public bool IsDying => life.Value == LifeState.Dead && Time.unscaledTime < deathScreenEnd;

        /// <summary>En segundos. En el anfitrión, exacto; en su dueño, el último recibido.</summary>
        public float Oxygen => IsServer ? exactOxygen : oxygen.Value;

        public bool IsFull => Oxygen >= suit.OxygenTime;

        /// <summary>De qué ha muerto. Se borra al revivir.</summary>
        public bool WasKilledByShark => wasKilledByShark.Value;

        /// <summary>Solo en el anfitrión. Ningún pez puede volver a golpearlo todavía.</summary>
        public bool IsProtected => Time.fixedTime < protectionEnd;

        /// <summary>Solo en el anfitrión, en tiempo de física.</summary>
        public float DeathTime { get; private set; }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                life.Value = avatar.InitialState.Life;
                SetOxygen(avatar.InitialState.Oxygen);
            }

            life.OnValueChanged += OnLifeChanged;
        }

        public override void OnNetworkDespawn() => life.OnValueChanged -= OnLifeChanged;

        void OnLifeChanged(LifeState previous, LifeState current)
        {
            if (previous == LifeState.Alive && current == LifeState.Dead)
            {
                deathScreenEnd = Time.unscaledTime + settings.DeathScreenTime;
            }
        }

        void FixedUpdate()
        {
            if (!IsSpawned || !IsServer || !IsAlive)
            {
                return;
            }

            if (avatar.IsAboard)
            {
                Refill();
            }
            else if (Water.AreEyesUnder(avatar.HostPosition) && !avatar.Crew.Dive.IsCrossing)
            {
                Breathe();
            }
        }

        void Breathe()
        {
            exactOxygen = Mathf.Max(0f, exactOxygen - Time.fixedDeltaTime);
            if (exactOxygen == 0f)
            {
                SetOxygen(0f);
                avatar.Crew.Match.Kill(avatar);
            }
            else if (Time.fixedTime >= nextShareTime)
            {
                SetOxygen(exactOxygen);
            }
        }

        void Refill()
        {
            if (!IsFull)
            {
                SetOxygen(suit.OxygenTime);
            }
        }

        void SetOxygen(float seconds)
        {
            exactOxygen = oxygen.Value = seconds;
            nextShareTime = Time.fixedTime + ShareInterval;
        }

        /// <summary>En el equipo de su dueño, cuando el anfitrión confirma el golpe.</summary>
        public void ShowHit() => Struck?.Invoke();

        // Órdenes, en el anfitrión

        /// <param name="oxygenLoss">Segundos.</param>
        /// <param name="protectionTime">Segundos sin poder recibir otro.</param>
        /// <returns>Cierto si lo ha matado.</returns>
        public bool TakeHit(float oxygenLoss, float protectionTime)
        {
            protectionEnd = Time.fixedTime + protectionTime;
            SetOxygen(Mathf.Max(0f, exactOxygen - oxygenLoss));
            if (exactOxygen > 0f)
            {
                return false;
            }

            wasKilledByShark.Value = true;
            avatar.Crew.Match.Kill(avatar);
            return true;
        }

        /// <summary>Que ningún pez lo golpee en este tiempo. No acorta la protección que ya tenga.</summary>
        public void Protect(float seconds) => protectionEnd = Mathf.Max(protectionEnd, Time.fixedTime + seconds);

        /// <param name="share">Parte de la reserva. Lo que pasa del total se pierde.</param>
        public void AddOxygen(float share)
        {
            SetOxygen(Mathf.Min(suit.OxygenTime, exactOxygen + share * suit.OxygenTime));
        }

        public void Die()
        {
            life.Value = LifeState.Dead;
            DeathTime = Time.fixedTime;
        }

        public void Revive()
        {
            life.Value = LifeState.Alive;
            wasKilledByShark.Value = false;
            SetOxygen(suit.OxygenTime);
        }
    }
}
