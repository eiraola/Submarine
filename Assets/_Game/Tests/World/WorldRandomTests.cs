using NUnit.Framework;

namespace Submarine.World.Tests
{
    /// <summary>
    /// Valores fijos, sacados también con .NET fuera de Unity. Si cambian, cambian todos los mapas y dejan de valer los guardados.
    /// </summary>
    public sealed class WorldRandomTests
    {
        [TestCase(0, 607535, -24, 0.026433771592597743)]
        [TestCase(1, 822465, -15, 0.9710027535867962)]
        [TestCase(-7, 668053, -33, 0.03464984225684331)]
        public void TheSequenceIsFixed(int seed, long next, int range, double unit)
        {
            var random = new WorldRandom(seed);
            Assert.AreEqual(next, random.Next(1000000));
            Assert.AreEqual(range, random.Range(-50, 50));
            Assert.AreEqual(unit, random.Unit());
        }

        [TestCase(0, 1733690162)]
        [TestCase(1, 885114184)]
        [TestCase(-7, 1289959065)]
        public void TheHashIsFixed(int seed, int hash) => Assert.AreEqual(hash, WorldRandom.Hash(seed, 1, 2, 3));

        [TestCase(0, 0.8333908257513423, 0.6576735647873618)]
        [TestCase(1, 0.6347904581531679, 0.6405688683875315)]
        [TestCase(-7, 0.3919799719645045, 0.36620395138887396)]
        public void TheNoiseIsFixed(int seed, double first, double second)
        {
            var noise = new WorldNoise(seed, 200.0);
            Assert.AreEqual(first, noise.At(123.0, -45.5));
            Assert.AreEqual(second, noise.At(-260.0, 250.0));
        }

        [Test]
        public void RangeIncludesBothEnds()
        {
            var random = new WorldRandom(5);
            var seen = new bool[3];
            for (var i = 0; i < 200; i++)
            {
                seen[random.Range(-1, 1) + 1] = true;
            }

            CollectionAssert.AreEqual(new[] { true, true, true }, seen);
        }

        [Test]
        public void TheNoiseHasNoSteps()
        {
            const double step = 0.5;
            const double maxChange = 0.02;
            var noise = new WorldNoise(3, 50.0);
            for (var x = -300.0; x < 300.0; x += step)
            {
                var value = noise.At(x, 17.0);
                Assert.That(value, Is.InRange(0.0, 1.0));
                Assert.AreEqual(value, noise.At(x + step, 17.0), maxChange, $"En {x}");
            }
        }
    }
}
