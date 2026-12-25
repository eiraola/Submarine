using System;
using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>Un sistema del reparto de energía.</summary>
    [Serializable]
    public struct EnergySystemData
    {
        [SerializeField] string name;

        [Tooltip("Unidades para funcionar al 100 %, por nivel de su mejora. El primero es el nivel 1.")]
        [SerializeField, Min(1)] int[] demands;

        [Tooltip("Unidades en una partida nueva.")]
        [SerializeField, Min(0)] int start;

        public EnergySystemData(string name, int[] demands, int start)
        {
            this.name = name;
            this.demands = demands;
            this.start = start;
        }

        public string Name => name;

        /// <summary>La posición 0 es el nivel 1.</summary>
        public IReadOnlyList<int> Demands => demands;
        public int Start => start;
    }
}
