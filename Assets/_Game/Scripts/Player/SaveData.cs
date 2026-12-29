using System;
using System.Collections.Generic;
using Submarine.Loot;
using Submarine.Piloting;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>La partida entera, tal como va al disco.</summary>
    [Serializable]
    public sealed class SaveData
    {
        /// <summary>Se sube al cambiar el significado de los datos o el orden de la tabla de objetos. No hay conversiones.</summary>
        public const int CurrentVersion = 1;

        public int Version;

        /// <summary>Ticks.</summary>
        public long SavedAtUtc;
        public int Money;

        /// <summary>Desde 1.</summary>
        public int SpeedLevel;

        /// <summary>Desde 1. 0 en las partidas anteriores a F11: es el nivel 1.</summary>
        public int DepthLevel;

        /// <summary>Un bit por <see cref="Station"/>.</summary>
        public byte Stations;

        /// <summary>Las del baúl.</summary>
        public int Cogs;

        /// <summary>Lo que queda en los lugares del mapa, y lo suelto. Su identificador no se usa al cargar.</summary>
        public List<LootEntry> Loot;

        /// <summary>Semilla del mapa. 0 en las partidas anteriores a F10.</summary>
        public int MapSeed;

        /// <summary>Comprobación del mapa de esa semilla: si ya no sale la misma, el mapa ha cambiado. 0 antes de F10.</summary>
        public int MapCheck;

        /// <summary>Unidades por sistema. Nulo o vacío en las partidas anteriores a F07; todo a cero es un reparto.</summary>
        public int[] Energy;

        /// <summary>Conectados y ausentes.</summary>
        public List<SavedPlayer> Players;

        /// <summary>Falso si continuar con estos datos rompería la partida.</summary>
        public bool IsValid(LootSettings loot, VesselSettings vessel)
        {
            return Version == CurrentVersion
                && SavedAtUtc >= 0 && SavedAtUtc <= DateTime.MaxValue.Ticks
                && Money >= 0
                && Cogs >= 0
                && SpeedLevel >= 1 && SpeedLevel <= vessel.SpeedLevels.Count
                && DepthLevel >= 0 && DepthLevel <= vessel.DepthLevels.Count
                && Stations >> vessel.StationPrices.Count == 0
                && IsLootValid(loot)
                && ArePlayersValid(loot);
        }

        bool IsLootValid(LootSettings settings)
        {
            if (Loot == null)
            {
                return false;
            }

            foreach (var entry in Loot)
            {
                if (entry.Stack.IsEmpty || entry.Stack.Item >= settings.Items.Count || !IsFinite(entry.Position))
                {
                    return false;
                }
            }

            return true;
        }

        bool ArePlayersValid(LootSettings settings)
        {
            if (Players == null)
            {
                return false;
            }

            var ids = new HashSet<string>();
            foreach (var player in Players)
            {
                if (!player.IsValid(settings) || !ids.Add(player.Id))
                {
                    return false;
                }
            }

            return true;
        }

        public static bool IsFinite(Vector3 point) => float.IsFinite(point.x) && float.IsFinite(point.y) && float.IsFinite(point.z);
    }

    /// <summary>Un jugador en el disco.</summary>
    [Serializable]
    public sealed class SavedPlayer
    {
        public string Id, Name;
        public bool IsAlive;
        public Vector3 Position;
        public Quaternion Rotation;
        public float Oxygen;

        /// <summary>Uno por espacio, también los vacíos. Seis en las partidas anteriores a F11.</summary>
        public ItemStack[] Items;
        public SuitLevels Suit;

        public static SavedPlayer From(string id, PlayerState state)
        {
            var items = new ItemStack[Inventory.SlotCount];
            for (var i = 0; i < items.Length; i++)
            {
                items[i] = state.Items[i];
            }

            return new SavedPlayer
            {
                Id = id,
                Name = state.Name,
                IsAlive = state.IsAlive,
                Position = state.Position,
                Rotation = state.Rotation,
                Oxygen = state.Oxygen,
                Items = items,
                Suit = state.Suit
            };
        }

        /// <summary>Siempre un objeto nuevo: cambiarlo no toca lo guardado.</summary>
        public PlayerState ToState()
        {
            return new PlayerState
            {
                Name = Name,
                Life = IsAlive ? LifeState.Alive : LifeState.Dead,
                Position = Position,
                Rotation = Rotation,
                Oxygen = Oxygen,
                Items = new Inventory(Items),
                Suit = Suit,
                IsFromDisk = true
            };
        }

        public bool IsValid(LootSettings settings)
        {
            // Una rotación nula no es una rotación.
            var rotationSize = Quaternion.Dot(Rotation, Rotation);
            return !string.IsNullOrEmpty(Id)
                && SaveData.IsFinite(Position)
                && float.IsFinite(rotationSize) && rotationSize > 0f
                && float.IsFinite(Oxygen) && Oxygen >= 0f
                && Suit.IsValid()
                && AreItemsValid(settings);
        }

        bool AreItemsValid(LootSettings settings)
        {
            if (Items == null || Items.Length > Inventory.SlotCount)
            {
                return false;
            }

            foreach (var stack in Items)
            {
                if (!stack.IsEmpty && stack.Item >= settings.Items.Count)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
