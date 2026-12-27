using System;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Loot
{
    /// <summary>El baúl de la cabina. Solo guarda ruedas, y no se sacan. Un tesoro se guarda convertido en ellas.</summary>
    public sealed class Trunk : NetworkBehaviour
    {
        [SerializeField] LootSettings settings;

        [Tooltip("En el interior del casco. Se apunta a su centro.")]
        [SerializeField] Transform box;

        readonly NetworkVariable<int> cogs = new NetworkVariable<int>();

        public LootSettings Settings => settings;
        public int Cogs => cogs.Value;

        /// <summary>En peso.</summary>
        public int Capacity => settings.TrunkCapacity;

        /// <summary>En el casco, donde se dibuja.</summary>
        public Vector3 Position => box.position;

        /// <summary>Solo en el anfitrión, al depositar.</summary>
        public event Action CogAdded;

        // Cuántas ruedas más caben con las que ya hay.
        static int RoomFor(int cogs, LootSettings settings)
        {
            return settings.TrunkCapacity / settings.Items[LootSettings.Cog].Weight - cogs;
        }

        /// <summary>Lo que guardaría ahora de este inventario: el tesoro si cabe entero y, si no, una rueda.</summary>
        /// <returns>Falso si no lleva nada que quepa.</returns>
        public bool TryChoose(Inventory items, out int item) => TryChoose(items, cogs.Value, settings, out item);

        /// <param name="cogs">Las que ya hay en el baúl.</param>
        public static bool TryChoose(Inventory items, int cogs, LootSettings settings, out int item)
        {
            var room = RoomFor(cogs, settings);
            item = Fits(LootSettings.Treasure) ? LootSettings.Treasure : LootSettings.Cog;
            return Fits(item);

            bool Fits(int kind) => items.CountOf(kind) > 0 && settings.Items[kind].Cogs <= room;
        }

        /// <summary>Solo en el anfitrión. Pasa al baúl lo que toca de este inventario.</summary>
        /// <returns>Falso si no cambia nada.</returns>
        public bool TryDeposit(ref Inventory items, out int item)
        {
            if (!TryChoose(items, out item))
            {
                return false;
            }

            items.TryRemoveOne(item);
            cogs.Value += settings.Items[item].Cogs;
            CogAdded?.Invoke();
            return true;
        }

        /// <summary>Solo en el anfitrión.</summary>
        public void SetCogs(int count) => cogs.Value = count;
    }
}
