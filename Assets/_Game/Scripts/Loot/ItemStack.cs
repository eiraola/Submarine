using System;
using Unity.Netcode;

namespace Submarine.Loot
{
    /// <summary>Varios objetos iguales. Sin ninguno es un espacio vacío.</summary>
    [Serializable]
    public struct ItemStack : INetworkSerializeByMemcpy, IEquatable<ItemStack>
    {
        /// <summary>Índice en <see cref="LootSettings.Items"/>.</summary>
        public byte Item;
        public byte Count;

        public ItemStack(int item, int count)
        {
            Item = (byte)item;
            Count = (byte)count;
        }

        public bool IsEmpty => Count == 0;

        public bool Equals(ItemStack other) => Item == other.Item && Count == other.Count;
    }
}
