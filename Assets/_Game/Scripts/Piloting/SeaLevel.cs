using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>
    /// Dónde queda la superficie del mar en este equipo. Solo hay una fosa cargada y cada una tiene sus alturas:
    /// lo pone el mapa al cargarla. Estático porque lo consultan todos los ensamblados y nunca hay dos mares.
    /// </summary>
    public static class SeaLevel
    {
        /// <summary>Altura de la superficie, en metros de Unity. 0 en la primera fosa.</summary>
        public static float Height { get; set; }

        /// <summary>Metros hasta la superficie, contando las fosas de encima.</summary>
        public static float DepthOf(Vector3 position) => Height - position.y;

        /// <summary>La altura de una profundidad.</summary>
        public static float HeightAt(float depth) => Height - depth;
    }
}
