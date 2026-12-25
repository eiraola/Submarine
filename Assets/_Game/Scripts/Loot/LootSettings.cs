using System;
using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Loot
{
    /// <summary>Tabla de objetos y límites editables. Solo lectura durante la partida.</summary>
    [CreateAssetMenu(menuName = "Submarine/Loot Settings", fileName = "LootSettings")]
    public sealed class LootSettings : ScriptableObject
    {
        /// <summary>Índice de la rueda dentada, el único botín.</summary>
        public const int Cog = 0;

        [Tooltip("La primera es la rueda dentada. Los puntos de la escena siguen este mismo orden.")]
        [SerializeField] LootItem[] items;

        [Header("Inventario")]
        [SerializeField, Min(1)] int maxWeight = 50;

        [Header("Recogida y depósito")]
        [Tooltip("Metros desde los ojos, para empezar.")]
        [SerializeField, Min(0f)] float reach = 2.5f;

        [Tooltip("Metros desde los ojos, mientras se mantiene la tecla.")]
        [SerializeField, Min(0f)] float holdReach = 3f;

        [Tooltip("Segundos.")]
        [SerializeField, Min(0f)] float pickUpTime = 0.5f;

        [Tooltip("Segundos entre una rueda y la siguiente.")]
        [SerializeField, Min(0.05f)] float depositInterval = 0.25f;

        [Header("Baúl")]
        [Tooltip("En peso.")]
        [SerializeField, Min(0)] int trunkCapacity = 20;

        public IReadOnlyList<LootItem> Items => items;
        public int MaxWeight => maxWeight;
        public float Reach => reach;
        public float HoldReach => holdReach;
        public float PickUpTime => pickUpTime;
        public float DepositInterval => depositInterval;
        public int TrunkCapacity => trunkCapacity;
    }

    [Serializable]
    public sealed class LootItem
    {
        [SerializeField] string name;
        [SerializeField, Min(1)] int weight = 1;

        [Tooltip("Cuántos caben en un espacio.")]
        [SerializeField, Range(1, 255)] int stackSize = 1;

        [Tooltip("Parte de la reserva que repone. 0 si no se puede usar.")]
        [SerializeField, Range(0f, 1f)] float oxygenShare;

        [Tooltip("Lo que paga la tienda por cada uno. 0 si no se vende.")]
        [SerializeField, Min(0)] int value;
        [SerializeField] LootView view;

        public string Name => name;
        public int Weight => weight;
        public int StackSize => stackSize;
        public float OxygenShare => oxygenShare;
        public int Value => value;
        public LootView View => view;
    }
}
