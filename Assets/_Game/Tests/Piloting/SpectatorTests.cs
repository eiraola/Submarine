using NUnit.Framework;
using Submarine.Player;

namespace Submarine.Piloting.Tests
{
    public sealed class SpectatorTests
    {
        [TestCase(0, 1, 2)]
        [TestCase(2, 1, 3)]
        [TestCase(3, 1, 0)]
        [TestCase(3, -1, 2)]
        [TestCase(2, -1, 0)]
        [TestCase(0, -1, 3)]
        public void SkipsTheDeadAndWrapsAround(int from, int step, int expected)
        {
            Assert.AreEqual(expected, Crew.FindNext(new[] { true, false, true, true }, from, step));
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void StaysOnTheOnlyOneAlive(int step)
        {
            Assert.AreEqual(1, Crew.FindNext(new[] { false, true, false }, 1, step));
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void FindsNobodyIfAllAreDead(int step)
        {
            Assert.AreEqual(-1, Crew.FindNext(new[] { false, false }, 0, step));
            Assert.AreEqual(-1, Crew.FindNext(new bool[0], 0, step));
        }

        // Al irse el observado se busca desde el anterior a su sitio, que puede ser el primero o quedar fuera por el final.
        [Test]
        public void StartsOutsideTheList()
        {
            Assert.AreEqual(0, Crew.FindNext(new[] { true, true }, -1, 1));
            Assert.AreEqual(0, Crew.FindNext(new[] { true, true }, 1, 1));
        }

        [Test]
        public void DefibrillatorStartsFree()
        {
            Assert.AreEqual(Seat.Nobody, DefibrillatorUse.Free.UserId);
        }
    }
}
