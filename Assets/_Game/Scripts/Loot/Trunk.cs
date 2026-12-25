using System;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Loot
{
    /// <summary>El baúl de la cabina. Solo guarda ruedas, y no se sacan.</summary>
    public sealed class Trunk : NetworkBehaviour
    {
        [SerializeField] LootSettings settings;

        [Tooltip("En el interior del casco. Se apunta a su centro.")]
        [SerializeField] Transform box;

        readonly NetworkVariable<int> cogs = new NetworkVariable<int>();

        public int Cogs => cogs.Value;

        /// <summary>En peso.</summary>
        public int Capacity => settings.TrunkCapacity;

        public bool HasRoom => RoomFor(cogs.Value, settings) > 0;

        /// <summary>En el casco, donde se dibuja.</summary>
        public Vector3 Position => box.position;

        /// <summary>Solo en el anfitrión, al depositar.</summary>
        public event Action CogAdded;

        /// <returns>Cuántas ruedas más caben con las que ya hay.</returns>
        public static int RoomFor(int cogs, LootSettings settings)
        {
            return settings.TrunkCapacity / settings.Items[LootSettings.Cog].Weight - cogs;
        }

        /// <summary>Solo en el anfitrión, con sitio libre.</summary>
        public void AddCog()
        {
            cogs.Value++;
            CogAdded?.Invoke();
        }

        /// <summary>Solo en el anfitrión.</summary>
        public void SetCogs(int count) => cogs.Value = count;
    }
}
