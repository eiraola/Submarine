using System;
using UnityEngine;

namespace Submarine.World
{
    /// <summary>Tamaño y forma del interior de un tipo de base.</summary>
    [Serializable]
    public sealed class InteriorSettings
    {
        [Tooltip("Los que tiene cada piso. Con 0 no hay interior.")]
        [SerializeField, Min(0)] int cubesPerFloor;

        [Tooltip("Lado de la cuadrícula de cada piso, en cubos.")]
        [SerializeField, Min(0)] int side;

        [Tooltip("Puertas, como mínimo, de la entrada a la sala más lejana.")]
        [SerializeField, Min(0)] int minDepth;

        [Tooltip("Mínimo y máximo.")]
        [SerializeField] Vector2Int floors = Vector2Int.one;

        [Tooltip("Huecos entre pisos que se añaden, si caben, al que ya une cada piso con el siguiente.")]
        [SerializeField, Min(0)] int extraShafts;

        [Tooltip("En centésimas. Cuanto más alto, ramas más largas y menos salas sin salida.")]
        [SerializeField, Range(0, 100)] int branchChance;

        public int CubesPerFloor => cubesPerFloor;
        public int Side => side;
        public int MinDepth => minDepth;
        public Vector2Int Floors => floors;
        public int ExtraShafts => extraShafts;
        public int BranchChance => branchChance;
    }
}
