using System.Collections.Generic;

namespace Submarine.Fauna
{
    /// <summary>La última embestida de cada pez, mientras no haya golpeado a nadie. Solo en el anfitrión.</summary>
    public sealed class ChargeLog
    {
        // Segundos desde que termina. Un aviso más tardío no cuenta.
        const double ReportTime = 1d;

        readonly Dictionary<ushort, FishEntry> legs = new Dictionary<ushort, FishEntry>();

        public void Record(FishEntry leg) => legs[leg.Id] = leg;

        /// <summary>Ya ha golpeado, o el pez ha desaparecido.</summary>
        public void Forget(ushort fishId) => legs.Remove(fishId);

        public void Clear() => legs.Clear();

        /// <summary>La embestida, si aún puede golpear.</summary>
        /// <param name="charge">Su número. Una anterior ya no cuenta.</param>
        /// <param name="now">Reloj de red.</param>
        public bool TryFind(ushort fishId, byte charge, double now, out FishEntry leg)
        {
            return legs.TryGetValue(fishId, out leg) && leg.Charge == charge && now < leg.EndTime + ReportTime;
        }
    }
}
