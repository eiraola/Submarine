using System;

namespace Submarine.World
{
    /// <summary>Ruido de Perlin de dos dimensiones, igual en cualquier equipo.</summary>
    public readonly struct WorldNoise
    {
        // La raíz de 1/2: también es lo máximo que da la mezcla de cuatro direcciones de largo 1.
        const double Half = 0.70710678118654752;

        static readonly double[] GradientX = { 1.0, Half, 0.0, -Half, -1.0, -Half, 0.0, Half };
        static readonly double[] GradientZ = { 0.0, Half, 1.0, Half, 0.0, -Half, -1.0, -Half };

        readonly int seed;
        readonly double width;

        /// <param name="width">Metros de cada ondulación.</param>
        public WorldNoise(int seed, double width)
        {
            this.seed = seed;
            this.width = width;
        }

        /// <summary>De 0 a 1.</summary>
        public double At(double x, double z)
        {
            x /= width;
            z /= width;
            var cellX = (int)Math.Floor(x);
            var cellZ = (int)Math.Floor(z);
            x -= cellX;
            z -= cellZ;
            var blendX = Smooth(x);
            var near = Lerp(Corner(cellX, cellZ, x, z), Corner(cellX + 1, cellZ, x - 1.0, z), blendX);
            var far = Lerp(Corner(cellX, cellZ + 1, x, z - 1.0), Corner(cellX + 1, cellZ + 1, x - 1.0, z - 1.0), blendX);
            var value = Lerp(near, far, Smooth(z)) / (2.0 * Half) + 0.5;
            return Math.Min(Math.Max(value, 0.0), 1.0);
        }

        double Corner(int cellX, int cellZ, double x, double z)
        {
            var gradient = WorldRandom.Hash(seed, cellX, cellZ) & (GradientX.Length - 1);
            return GradientX[gradient] * x + GradientZ[gradient] * z;
        }

        static double Smooth(double t) => t * t * t * (t * (t * 6.0 - 15.0) + 10.0);

        static double Lerp(double a, double b, double t) => a + (b - a) * t;
    }
}
