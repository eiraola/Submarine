using System.Collections.Generic;

namespace Submarine.Player
{
    /// <summary>Cuándo sigue, espera o termina la partida.</summary>
    public static class MatchRules
    {
        /// <param name="alivePresent">Vivos conectados.</param>
        /// <param name="aliveAbsent">Vivos que se han desconectado.</param>
        public static MatchPhase Evaluate(int alivePresent, int aliveAbsent)
        {
            if (alivePresent > 0)
            {
                return MatchPhase.Playing;
            }

            return aliveAbsent > 0 ? MatchPhase.Waiting : MatchPhase.Ended;
        }

        /// <returns>«Ana», «Ana y Beto» o «Ana, Beto y Carla».</returns>
        public static string JoinNames(IReadOnlyList<string> names)
        {
            var text = string.Empty;
            for (var i = 0; i < names.Count; i++)
            {
                var separator = i == 0 ? string.Empty : i == names.Count - 1 ? " y " : ", ";
                text += separator + names[i];
            }

            return text;
        }
    }
}
