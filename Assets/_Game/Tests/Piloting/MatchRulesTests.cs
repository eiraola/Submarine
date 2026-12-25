using NUnit.Framework;
using Submarine.Player;

namespace Submarine.Piloting.Tests
{
    public sealed class MatchRulesTests
    {
        [TestCase(1, 0, MatchPhase.Playing)]
        [TestCase(2, 3, MatchPhase.Playing)]
        [TestCase(0, 1, MatchPhase.Waiting)]
        [TestCase(0, 0, MatchPhase.Ended)]
        public void PhaseDependsOnWhoIsAlive(int present, int absent, MatchPhase expected)
        {
            Assert.AreEqual(expected, MatchRules.Evaluate(present, absent));
        }

        [TestCase("", new string[0])]
        [TestCase("Ana", new[] { "Ana" })]
        [TestCase("Ana y Beto", new[] { "Ana", "Beto" })]
        [TestCase("Ana, Beto y Carla", new[] { "Ana", "Beto", "Carla" })]
        public void JoinsNames(string expected, string[] names)
        {
            Assert.AreEqual(expected, MatchRules.JoinNames(names));
        }
    }
}
