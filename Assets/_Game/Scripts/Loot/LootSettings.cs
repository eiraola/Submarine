using System;
using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Loot
{
    /// <summary>Tabla de objetos y límites editables. Solo lectura durante la partida.</summary>
    [CreateAssetMenu(menuName = "Submarine/Loot Settings", fileName = "LootSettings")]
    public sealed class LootSettings : ScriptableObject
    {
        /// <summary>Índice de la rueda dentada.</summary>
        public const int Cog = 0;

        /// <summary>Índice del tesoro. Al guardarlo se convierte en ruedas.</summary>
        public const int Treasure = 4;

        /// <summary>Índice del atún.</summary>
        public const int Tuna = 5;

        /// <summary>Índice del alga.</summary>
        public const int Seaweed = 6;

        /// <summary>Índice de la concha.</summary>
        public const int Shell = 7;

        [Tooltip("La primera es la rueda dentada. Los puntos de la escena siguen este mismo orden.")]
        [SerializeField] LootItem[] items;

        [Tooltip("En el orden de las filas de la cocina.")]
        [SerializeField] Recipe[] recipes;

        [Header("Recogida y depósito")]
        [Tooltip("Metros desde los ojos, para empezar.")]
        [SerializeField, Min(0f)] float reach = 2.5f;

        [Tooltip("Metros desde los ojos, mientras se mantiene la tecla.")]
        [SerializeField, Min(0f)] float holdReach = 3f;

        [Tooltip("Segundos.")]
        [SerializeField, Min(0f)] float pickUpTime = 0.5f;

        [Tooltip("Segundos entre un objeto y el siguiente.")]
        [SerializeField, Min(0.05f)] float depositInterval = 0.25f;

        [Header("Cocina")]
        [Tooltip("Segundos.")]
        [SerializeField, Min(0.1f)] float cookTime = 3f;

        [Tooltip("Metros desde los ojos a los que se cancela.")]
        [SerializeField, Min(0f)] float cookReach = 3f;

        [Header("Baúl")]
        [Tooltip("En peso.")]
        [SerializeField, Min(0)] int trunkCapacity = 20;

        public IReadOnlyList<LootItem> Items => items;
        public IReadOnlyList<Recipe> Recipes => recipes;
        public float Reach => reach;
        public float HoldReach => holdReach;
        public float PickUpTime => pickUpTime;
        public float DepositInterval => depositInterval;
        public float CookTime => cookTime;
        public float CookReach => cookReach;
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

        [SerializeField] ItemEffect effect;

        [Tooltip("Segundos que dura.")]
        [SerializeField, Min(0f)] float effectTime;

        [Tooltip("Lo que paga la tienda por cada uno. 0 si no se vende.")]
        [SerializeField, Min(0)] int value;

        [Tooltip("Las ruedas que suma al baúl. 0 si no se guarda en él.")]
        [SerializeField, Min(0)] int cogs;
        [SerializeField] LootView view;

        public string Name => name;
        public int Weight => weight;
        public int StackSize => stackSize;
        public float OxygenShare => oxygenShare;
        public ItemEffect Effect => effect;
        public float EffectTime => effectTime;
        public int Value => value;
        public int Cogs => cogs;
        public LootView View => view;
    }
}
