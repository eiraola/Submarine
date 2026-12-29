using System;
using Submarine.Loot;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Lo que ha comido el jugador y hasta cuándo le dura. Lo cambia el anfitrión y solo lo lee también su dueño.</summary>
    public sealed class PlayerEffects : NetworkBehaviour
    {
        [SerializeField] DiverSettings settings;

        // Hora del servidor a la que acaba cada uno.
        readonly NetworkVariable<double> swimEnd = new NetworkVariable<double>(0.0, NetworkVariableReadPermission.Owner);
        readonly NetworkVariable<double> resistanceEnd = new NetworkVariable<double>(0.0, NetworkVariableReadPermission.Owner);

        /// <summary>Por cuánto se multiplica la velocidad de nado.</summary>
        public float SwimFactor => SecondsLeft(ItemEffect.Swim) > 0f ? settings.FoodSwimFactor : 1f;

        /// <summary>Por cuánto se multiplica lo que quita un golpe.</summary>
        public float HitFactor => SecondsLeft(ItemEffect.Resistance) > 0f ? settings.FoodHitFactor : 1f;

        /// <summary>0 si no está activo.</summary>
        /// <param name="effect">Uno de los de la comida.</param>
        public float SecondsLeft(ItemEffect effect)
        {
            return IsSpawned ? (float)Math.Max(0.0, EndOf(effect).Value - NetworkManager.ServerTime.Time) : 0f;
        }

        // Por la doble pulsación: un plato igual, recién comido, no daría nada.
        const float RepeatGap = 1f;

        /// <summary>Si ese efecto ha empezado hace menos de un segundo con un plato que dura lo mismo.</summary>
        /// <param name="secondsLeft">Lo que le queda. En un cliente puede pasar un poco de lo que dura el plato.</param>
        public static bool HasJustBegun(float secondsLeft, float effectTime) => Mathf.Abs(effectTime - secondsLeft) < RepeatGap;

        NetworkVariable<double> EndOf(ItemEffect effect) => effect == ItemEffect.Swim ? swimEnd : resistanceEnd;

        // Órdenes, en el anfitrión

        /// <summary>Desde ahora: no se suma a lo que quede.</summary>
        public void Begin(ItemEffect effect, float seconds) => EndOf(effect).Value = NetworkManager.ServerTime.Time + seconds;

        public void Clear() => swimEnd.Value = resistanceEnd.Value = 0.0;
    }
}
