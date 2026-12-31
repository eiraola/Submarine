using System;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Loot
{
    /// <summary>Un objeto del mundo, tal como viaja por la red y se guarda.</summary>
    [Serializable]
    public struct LootEntry : INetworkSerializeByMemcpy, IEquatable<LootEntry>
    {
        /// <summary>Desde 1. No se repite en la sesión: una recogida lo guarda y nunca acierta a otro objeto.</summary>
        public ushort Id;
        public ItemStack Stack;
        public Vector3 Position;

        /// <summary>La fosa en la que está, desde 0. Las partidas guardadas con todo el mapa a la vez no lo tienen: 0.</summary>
        public byte Layer;

        public bool Equals(LootEntry other)
        {
            return Id == other.Id && Stack.Equals(other.Stack) && Position == other.Position && Layer == other.Layer;
        }
    }
}
