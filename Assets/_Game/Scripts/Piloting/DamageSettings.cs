using System;
using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>Con qué probabilidad sale cada nivel de avería a partir de cierto daño. El nivel 3 es el resto.</summary>
    [Serializable]
    public struct FaultOdds
    {
        [Tooltip("Parte de la vida máxima, de 0 a 1.")]
        [SerializeField, Range(0f, 1f)] float minShare;

        [Tooltip("%")]
        [SerializeField, Range(0f, 100f)] float level1;

        [Tooltip("%")]
        [SerializeField, Range(0f, 100f)] float level2;

        public FaultOdds(float minShare, float level1, float level2)
        {
            this.minShare = minShare;
            this.level1 = level1;
            this.level2 = level2;
        }

        public float MinShare => minShare;
        public float Level1 => level1;
        public float Level2 => level2;
    }

    /// <summary>Valores editables de los golpes, las averías y su reparación. Solo lectura durante la partida.</summary>
    [CreateAssetMenu(menuName = "Submarine/Damage Settings", fileName = "DamageSettings")]
    public sealed class DamageSettings : ScriptableObject
    {
        [Header("Golpes")]
        [Tooltip("Vida del casco.")]
        [SerializeField, Min(1f)] float maxHull = 100f;

        [Tooltip("m/s contra la superficie. Hasta aquí no hay daño.")]
        [SerializeField, Min(0f)] float safeSpeed = 2f;

        [Tooltip("Vida por cada m/s de más.")]
        [SerializeField, Min(0f)] float damagePerSpeed = 3.5f;

        [Tooltip("Parte del daño que quitan los escudos con toda su energía, de 0 a 1.")]
        [SerializeField, Range(0f, 1f)] float shieldReduction = 0.5f;

        [Tooltip("Segundos. Los contactos a menos de este tiempo del primero son el mismo choque.")]
        [SerializeField, Min(0f)] float hitWindow = 1f;

        [Tooltip("Vida. Desde aquí hacia abajo, el casco está crítico.")]
        [SerializeField, Min(0f)] float criticalHull = 25f;

        [Header("Averías")]
        [Tooltip("Parte de la vida máxima, de 0 a 1. Un golpe que quita menos no abre avería.")]
        [SerializeField, Range(0f, 1f)] float faultShare = 0.1f;

        [Tooltip("De menos a más daño. Un golpe con avería por debajo del primero usa el primero.")]
        [SerializeField] FaultOdds[] faultOdds =
        {
            new FaultOdds(0.1f, 75f, 25f),
            new FaultOdds(0.2f, 40f, 45f),
            new FaultOdds(0.35f, 15f, 45f),
            new FaultOdds(0.5f, 0f, 30f)
        };

        [Tooltip("Unidades de energía que quita cada nivel, desde el 1.")]
        [SerializeField] int[] faultEnergy = { 2, 4, 6 };

        [Tooltip("Unidades de energía que quedan siempre.")]
        [SerializeField, Min(0)] int minEnergy = 3;

        [Header("Presión")]
        [Tooltip("Segundos entre golpes, y los que hay que pasar fuera del exceso para que la cuenta vuelva a cero.")]
        [SerializeField, Min(0.1f)] float pressureInterval = 15f;

        [Tooltip("Metros por debajo del límite que aún no dañan.")]
        [SerializeField, Min(0f)] float pressureMargin = 5f;

        [Tooltip("Vida que quita cada golpe en el mismo límite.")]
        [SerializeField, Min(0f)] float pressureDamage = 5f;

        [Tooltip("Vida de más por cada 100 m de exceso.")]
        [SerializeField, Min(0f)] float pressureDamagePerHundred = 5f;

        [Tooltip("Metros de exceso de cada fila de Fault Odds.")]
        [SerializeField, Min(1f)] float pressureMetersPerRow = 50f;

        [Tooltip("Metros antes del límite a los que se avisa.")]
        [SerializeField, Min(0f)] float limitWarning = 50f;

        [Tooltip("Metros que hay que subir desde el aviso para que vuelva a darse.")]
        [SerializeField, Min(0f)] float limitWarningReset = 10f;

        [Header("Reparación")]
        [Tooltip("Segundos de cada paso.")]
        [SerializeField, Min(0.1f)] float stepTime = 2f;

        [Tooltip("Golpes de martillo de una abolladura.")]
        [SerializeField, Min(1)] int hammerBlows = 5;

        [Tooltip("Segundos entre dos golpes de martillo.")]
        [SerializeField, Min(0f)] float blowInterval = 0.5f;

        [Tooltip("Segundos sin usarla hasta que una herramienta vuelve sola a su hueco.")]
        [SerializeField, Min(0f)] float toolTimeout = 30f;

        [Tooltip("Metros. Distancia máxima de los ojos a la avería o al hueco mirado.")]
        [SerializeField, Min(0f)] float range = 2.5f;

        public float MaxHull => maxHull;
        public float SafeSpeed => safeSpeed;
        public float DamagePerSpeed => damagePerSpeed;
        public float ShieldReduction => shieldReduction;
        public float HitWindow => hitWindow;
        public float CriticalHull => criticalHull;
        public float FaultShare => faultShare;
        public IReadOnlyList<FaultOdds> FaultOdds => faultOdds;

        /// <summary>La posición 0 es el nivel 1.</summary>
        public IReadOnlyList<int> FaultEnergy => faultEnergy;
        public int MinEnergy => minEnergy;
        public float PressureInterval => pressureInterval;
        public float PressureMargin => pressureMargin;
        public float PressureDamage => pressureDamage;
        public float PressureDamagePerHundred => pressureDamagePerHundred;
        public float PressureMetersPerRow => pressureMetersPerRow;
        public float LimitWarning => limitWarning;
        public float LimitWarningReset => limitWarningReset;
        public float StepTime => stepTime;
        public int HammerBlows => hammerBlows;
        public float BlowInterval => blowInterval;
        public float ToolTimeout => toolTimeout;
        public float Range => range;
    }
}
