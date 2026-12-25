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
        [SerializeField] DiverSettings settings;

        readonly NetworkVariable<LifeState> life = new NetworkVariable<LifeState>();
        readonly NetworkVariable<float> oxygen = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Owner);

        // La cuenta exacta, solo en el anfitrión.
        float exactOxygen, nextShareTime;

        // En este equipo, en tiempo real.
        float deathScreenEnd;

        public LifeState Life => life.Value;
        public bool IsAlive => life.Value == LifeState.Alive;

        /// <summary>Acaba de morir: aún no ve nada. Quien vuelve ya muerto no pasa por aquí.</summary>
        public bool IsDying => life.Value == LifeState.Dead && Time.unscaledTime < deathScreenEnd;

        /// <summary>En segundos. En el anfitrión, exacto; en su dueño, el último recibido.</summary>
        public float Oxygen => IsServer ? exactOxygen : oxygen.Value;

        public bool IsFull => Oxygen >= settings.OxygenTime;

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
            else if (Water.AreEyesUnder(avatar.HostPosition))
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
                SetOxygen(settings.OxygenTime);
            }
        }

        void SetOxygen(float seconds)
        {
            exactOxygen = oxygen.Value = seconds;
            nextShareTime = Time.fixedTime + ShareInterval;
        }

        // Órdenes, en el anfitrión

        /// <param name="share">Parte de la reserva. Lo que pasa del total se pierde.</param>
        public void AddOxygen(float share)
        {
            SetOxygen(Mathf.Min(settings.OxygenTime, exactOxygen + share * settings.OxygenTime));
        }

        public void Die()
        {
            life.Value = LifeState.Dead;
            DeathTime = Time.fixedTime;
        }

        public void Revive()
        {
            life.Value = LifeState.Alive;
            SetOxygen(settings.OxygenTime);
        }
    }
}
