using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>El traje del jugador y lo que da cada nivel. Lo cambia el anfitrión y solo lo lee también su dueño.</summary>
    public sealed class PlayerSuit : NetworkBehaviour
    {
        [SerializeField] PlayerAvatar avatar;
        [SerializeField] DiverSettings settings;

        readonly NetworkVariable<SuitLevels> levels = new NetworkVariable<SuitLevels>(default, NetworkVariableReadPermission.Owner);

        // Del último disparo. Solo en el propietario.
        float shotTime = float.NegativeInfinity;

        public SuitLevels Levels => levels.Value;
        public DiverSettings Settings => settings;

        /// <summary>Espacios del inventario.</summary>
        public int Slots => settings.SuitSlots[IndexOf(Upgrade.Cargo)];

        /// <summary>Con el cuerpo que lleve a la espalda.</summary>
        public int MaxWeight => settings.SuitWeights[IndexOf(Upgrade.Cargo)];

        /// <summary>Segundos con la reserva llena.</summary>
        public float OxygenTime => settings.SuitOxygenTimes[IndexOf(Upgrade.Oxygen)];

        /// <summary>m/s, en cualquier dirección.</summary>
        public float SwimSpeed => settings.SuitSwimSpeeds[IndexOf(Upgrade.Fins)];

        /// <summary>Segundos entre dos disparos.</summary>
        public float HarpoonWait => settings.SuitHarpoonWaits[IndexOf(Upgrade.HarpoonWait)];

        /// <summary>m/s.</summary>
        public float HarpoonSpeed => settings.SuitHarpoonSpeeds[IndexOf(Upgrade.HarpoonSpeed)];

        /// <summary>De 0 a 1. Con 1 puede disparar. Solo en el propietario: el anfitrión lleva su propia cuenta.</summary>
        public float HarpoonCharge => Mathf.Clamp01((Time.time - shotTime) / HarpoonWait);

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                levels.Value = avatar.InitialState.Suit;
            }
        }

        /// <summary>Los segundos que quita de verdad un golpe, también con lo que ha comido.</summary>
        /// <param name="oxygenLoss">Los que quita con el traje inicial.</param>
        public float ReduceHit(float oxygenLoss)
        {
            var hits = settings.SuitHitLosses;
            return oxygenLoss * hits[IndexOf(Upgrade.Armor)] / hits[0] * avatar.Effects.HitFactor;
        }

        /// <summary>El propietario acaba de disparar: vuelve a empezar la espera.</summary>
        public void StartHarpoonWait() => shotTime = Time.time;

        // Órdenes, en el anfitrión

        public void Set(Upgrade line, int level) => levels.Value = levels.Value.With(line, level);

        /// <summary>El traje inicial.</summary>
        public void Reset() => levels.Value = default;

        // El nivel 1 es la posición 0.
        int IndexOf(Upgrade line) => levels.Value.LevelOf(line) - 1;
    }
}
