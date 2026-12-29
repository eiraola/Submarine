using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Loot
{
    /// <summary>Por qué no cabe todo.</summary>
    public enum PickupBlock
    {
        None,
        NoSlots,
        TooHeavy
    }

    /// <summary>Lo que lleva un jugador. Cada espacio tiene su sitio fijo. El valor por defecto es un inventario vacío.</summary>
    public struct Inventory : INetworkSerializeByMemcpy, IEquatable<Inventory>
    {
        /// <summary>Los que puede haber. Los que tiene un jugador dependen de su traje.</summary>
        public const int SlotCount = 10;

        // Por defecto tiene longitud 0: lo que queda fuera es un espacio vacío.
        FixedList32Bytes<ItemStack> slots;

        /// <param name="stacks">Uno por espacio, también los vacíos. Los que falten quedan vacíos.</param>
        public Inventory(ItemStack[] stacks)
        {
            slots = new FixedList32Bytes<ItemStack> { Length = SlotCount };
            for (var i = 0; i < stacks.Length; i++)
            {
                slots[i] = stacks[i];
            }
        }

        public readonly ItemStack this[int slot] => slot < slots.Length ? slots[slot] : default;

        public readonly int CountOf(int item)
        {
            var count = 0;
            for (var i = 0; i < SlotCount; i++)
            {
                if (this[i].Item == item)
                {
                    count += this[i].Count;
                }
            }

            return count;
        }

        /// <summary>Las ruedas que lleva, con cada tesoro convertido en las suyas.</summary>
        public readonly int CountCogs(LootSettings settings) =>
            CountOf(LootSettings.Cog) + CountOf(LootSettings.Treasure) * settings.Items[LootSettings.Treasure].Cogs;

        public readonly int Weight(LootSettings settings)
        {
            var weight = 0;
            for (var i = 0; i < SlotCount; i++)
            {
                if (!this[i].IsEmpty)
                {
                    weight += this[i].Count * settings.Items[this[i].Item].Weight;
                }
            }

            return weight;
        }

        /// <param name="slotCount">Los espacios que tiene.</param>
        /// <param name="maxWeight">El de los objetos, sin contar un cuerpo.</param>
        /// <param name="block">Si no cabe todo, el motivo. Los espacios van antes que el peso.</param>
        /// <returns>Cuántas caben.</returns>
        public readonly int RoomFor(ItemStack stack, LootSettings settings, int slotCount, int maxWeight, out PickupBlock block)
        {
            var item = settings.Items[stack.Item];
            var bySlots = 0;
            for (var i = 0; i < slotCount; i++)
            {
                bySlots += RoomInSlot(i, stack.Item, item.StackSize);
            }

            // Quien acaba de coger un cuerpo puede pasarse un momento, hasta que le llega lo que se le ha caído.
            var byWeight = Mathf.Max(0, maxWeight - Weight(settings)) / item.Weight;
            block = bySlots < stack.Count ? PickupBlock.NoSlots
                : byWeight < stack.Count ? PickupBlock.TooHeavy
                : PickupBlock.None;
            return Mathf.Min(stack.Count, bySlots, byWeight);
        }

        /// <summary>Primero completa las pilas a medias y después ocupa espacios vacíos.</summary>
        /// <param name="slotCount">Los espacios que tiene.</param>
        /// <param name="maxWeight">El de los objetos, sin contar un cuerpo.</param>
        /// <returns>Cuántas ha guardado.</returns>
        public int Add(ItemStack stack, LootSettings settings, int slotCount, int maxWeight)
        {
            var added = RoomFor(stack, settings, slotCount, maxWeight, out _);
            var pending = added;
            var stackSize = settings.Items[stack.Item].StackSize;
            slots.Length = SlotCount;
            for (var i = 0; i < slotCount; i++)
            {
                if (!slots[i].IsEmpty)
                {
                    pending -= Fill(i, stack.Item, pending, stackSize);
                }
            }

            for (var i = 0; i < slotCount; i++)
            {
                pending -= Fill(i, stack.Item, pending, stackSize);
            }

            return added;
        }

        /// <summary>Del último espacio que lo tenga.</summary>
        public bool TryRemoveOne(int item)
        {
            for (var i = slots.Length - 1; i >= 0; i--)
            {
                if (!slots[i].IsEmpty && slots[i].Item == item)
                {
                    RemoveOneAt(i);
                    return true;
                }
            }

            return false;
        }

        /// <summary>De un espacio ocupado.</summary>
        public void RemoveOneAt(int slot)
        {
            var stack = slots[slot];
            slots[slot] = stack.Count == 1 ? default : new ItemStack(stack.Item, stack.Count - 1);
        }

        public readonly bool HasIngredients(Recipe recipe)
        {
            foreach (var ingredient in recipe.Ingredients)
            {
                if (CountOf(ingredient.Item) < ingredient.Count)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Gasta los ingredientes y guarda el resultado, que puede ocupar el sitio que dejan. O todo, o nada.</summary>
        /// <param name="slotCount">Los espacios que tiene.</param>
        /// <param name="maxWeight">El de los objetos, sin contar un cuerpo.</param>
        /// <param name="result">Cómo queda. Sin cambios si no se puede.</param>
        public readonly bool TryCook(Recipe recipe, LootSettings settings, int slotCount, int maxWeight, out Inventory result)
        {
            result = this;
            if (!HasIngredients(recipe))
            {
                return false;
            }

            foreach (var ingredient in recipe.Ingredients)
            {
                for (var left = ingredient.Count; left > 0; left--)
                {
                    result.TryRemoveOne(ingredient.Item);
                }
            }

            if (result.Add(recipe.Result, settings, slotCount, maxWeight) == recipe.Result.Count)
            {
                return true;
            }

            result = this;
            return false;
        }

        /// <summary>Saca todos los de este objeto y los devuelve, cada pila en su mismo espacio.</summary>
        public Inventory RemoveAll(int item)
        {
            var removed = new Inventory { slots = { Length = SlotCount } };
            for (var i = 0; i < SlotCount; i++)
            {
                if (this[i].Item == item)
                {
                    removed.slots[i] = RemoveAt(i);
                }
            }

            return removed;
        }

        /// <summary>
        /// Conserva lo que quepa en este peso, desde el primer espacio, y devuelve el resto. Una pila se puede partir.
        /// </summary>
        public Inventory TakeExcess(int maxWeight, LootSettings settings)
        {
            var excess = new Inventory { slots = { Length = SlotCount } };
            var room = maxWeight;
            for (var i = 0; i < SlotCount; i++)
            {
                var stack = this[i];
                if (stack.IsEmpty)
                {
                    continue;
                }

                var weight = settings.Items[stack.Item].Weight;
                var kept = Mathf.Min(stack.Count, room / weight);
                room -= kept * weight;
                if (kept < stack.Count)
                {
                    slots[i] = kept == 0 ? default : new ItemStack(stack.Item, kept);
                    excess.slots[i] = new ItemStack(stack.Item, stack.Count - kept);
                }
            }

            return excess;
        }

        /// <summary>Vacía el espacio y devuelve lo que había.</summary>
        public ItemStack RemoveAt(int slot)
        {
            var stack = this[slot];
            if (!stack.IsEmpty)
            {
                slots[slot] = default;
            }

            return stack;
        }

        public readonly bool Equals(Inventory other)
        {
            for (var i = 0; i < SlotCount; i++)
            {
                if (!this[i].Equals(other[i]))
                {
                    return false;
                }
            }

            return true;
        }

        readonly int RoomInSlot(int slot, int item, int stackSize)
        {
            var current = this[slot];
            return current.IsEmpty ? stackSize : current.Item == item ? stackSize - current.Count : 0;
        }

        int Fill(int slot, int item, int count, int stackSize)
        {
            var added = Mathf.Min(count, RoomInSlot(slot, item, stackSize));
            if (added > 0)
            {
                slots[slot] = new ItemStack(item, slots[slot].Count + added);
            }

            return added;
        }
    }
}
