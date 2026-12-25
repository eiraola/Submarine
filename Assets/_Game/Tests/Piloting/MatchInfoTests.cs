using NUnit.Framework;
using Submarine.Player;

namespace Submarine.Piloting.Tests
{
    public sealed class MatchInfoTests
    {
        // Netcode no envía un cambio si el valor nuevo es igual.
        [Test]
        public void EqualsTellsADestructionApart()
        {
            var ended = new MatchInfo { Phase = MatchPhase.Ended, Names = "Ana", DeathDepth = 20f, Cogs = 3 };
            var destroyed = ended;
            Assert.IsTrue(ended.Equals(destroyed));

            destroyed.IsDestroyed = true;
            Assert.IsFalse(ended.Equals(destroyed));
        }
    }
}
