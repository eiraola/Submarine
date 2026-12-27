namespace Submarine.World
{
    /// <summary>
    /// Azar propio, solo con enteros: la misma semilla da lo mismo en cualquier equipo.
    /// Una instancia por tarea, para que un sorteo nuevo no cambie los de las demás.
    /// </summary>
    public sealed class WorldRandom
    {
        // SplitMix64.
        const ulong Step = 0x9E3779B97F4A7C15UL;
        const ulong MixA = 0xBF58476D1CE4E5B9UL;
        const ulong MixB = 0x94D049BB133111EBUL;

        // Un double guarda 53 bits exactos.
        const int UnusedBits = 11;
        const double Unit53 = 1.0 / (1UL << 53);

        ulong state;

        public WorldRandom(int seed)
        {
            state = (uint)seed;
        }

        /// <summary>De 0 a max, sin incluirlo.</summary>
        public long Next(long max) => (long)(NextBits() % (ulong)max);

        /// <summary>De min a max, los dos incluidos.</summary>
        public int Range(int min, int max) => min + (int)Next((long)max - min + 1);

        /// <summary>De 0 a 1, sin incluir el 1.</summary>
        public double Unit() => (NextBits() >> UnusedBits) * Unit53;

        ulong NextBits()
        {
            state += Step;
            return Mix(state);
        }

        public static int Hash(int a, int b, int c = 0, int d = 0)
        {
            var hash = Mix((uint)a + Step);
            hash = Mix(hash + (uint)b + Step);
            hash = Mix(hash + (uint)c + Step);
            return (int)Mix(hash + (uint)d + Step);
        }

        /// <summary>En centésimas, para resumir una medida con <see cref="Hash"/>.</summary>
        public static int Round(double value) => (int)System.Math.Floor(value * 100.0 + 0.5);

        static ulong Mix(ulong value)
        {
            value = (value ^ (value >> 30)) * MixA;
            value = (value ^ (value >> 27)) * MixB;
            return value ^ (value >> 31);
        }
    }
}
