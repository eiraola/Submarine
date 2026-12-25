using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;

namespace Submarine.Piloting
{
    /// <summary>Unidades de energía de cada sistema. El valor por defecto es «aún sin datos», con todo a cero.</summary>
    public struct EnergyAllocation : INetworkSerializeByMemcpy, IEquatable<EnergyAllocation>
    {
        // Una posición por sistema, en el orden de EnergySystem.
        FixedList32Bytes<byte> units;

        public EnergyAllocation(IReadOnlyList<int> units)
        {
            this.units = new FixedList32Bytes<byte> { Length = units.Count };
            for (var i = 0; i < units.Count; i++)
            {
                this.units[i] = (byte)units[i];
            }
        }

        public readonly int Total
        {
            get
            {
                var total = 0;
                for (var i = 0; i < units.Length; i++)
                {
                    total += units[i];
                }

                return total;
            }
        }

        public readonly int UnitsOf(EnergySystem system) => (int)system < units.Length ? units[(int)system] : 0;

        /// <summary>Pone o quita una unidad. Solo cambia algo si devuelve <see cref="EnergyResult.Done"/>.</summary>
        /// <param name="demand">El tope del sistema.</param>
        /// <param name="available">Unidades a repartir entre todos.</param>
        public EnergyResult Change(EnergySystem system, bool isAdding, int demand, int available)
        {
            var current = UnitsOf(system);
            if (!isAdding)
            {
                if (current == 0)
                {
                    return EnergyResult.AtZero;
                }

                units[(int)system] = (byte)(current - 1);
                return EnergyResult.Done;
            }

            if (current >= demand)
            {
                return EnergyResult.AtMaximum;
            }

            if (Total >= available)
            {
                return EnergyResult.NoFreeEnergy;
            }

            units[(int)system] = (byte)(current + 1);
            return EnergyResult.Done;
        }

        /// <summary>
        /// Quita lo que sobra: una unidad a cada sistema con energía, por rondas. En la última, si no llega para todos, a los que
        /// más tienen y, en empate, al primero.
        /// </summary>
        /// <param name="available">Desde 0.</param>
        public void Trim(int available)
        {
            var excess = Total - available;
            while (excess > 0)
            {
                var powered = CountPowered();
                if (excess < powered)
                {
                    TakeFromLargest(excess);
                    return;
                }

                for (var i = 0; i < units.Length; i++)
                {
                    if (units[i] > 0)
                    {
                        units[i]--;
                    }
                }

                excess -= powered;
            }
        }

        readonly int CountPowered()
        {
            var count = 0;
            for (var i = 0; i < units.Length; i++)
            {
                if (units[i] > 0)
                {
                    count++;
                }
            }

            return count;
        }

        // Una unidad a cada uno, todos distintos. Se elige con el reparto de antes de quitar.
        void TakeFromLargest(int count)
        {
            var before = units;
            for (; count > 0; count--)
            {
                var largest = 0;
                for (var i = 1; i < before.Length; i++)
                {
                    if (before[i] > before[largest])
                    {
                        largest = i;
                    }
                }

                units[largest]--;
                before[largest] = 0;
            }
        }

        public readonly int[] ToArray()
        {
            var copy = new int[units.Length];
            for (var i = 0; i < copy.Length; i++)
            {
                copy[i] = units[i];
            }

            return copy;
        }

        // Netcode no envía un cambio que considere igual.
        public readonly bool Equals(EnergyAllocation other)
        {
            if (units.Length != other.units.Length)
            {
                return false;
            }

            for (var i = 0; i < units.Length; i++)
            {
                if (units[i] != other.units[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
