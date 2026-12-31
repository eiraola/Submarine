using System;
using Submarine.Loot;
using Submarine.Piloting;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Submarine.Player
{
    /// <summary>
    /// Lo que lleva el jugador. Lo escribe el anfitrión y solo lo lee también su dueño, que pide recoger, depositar, usar y cocinar.
    /// Los tiempos los mide el dueño; el anfitrión comprueba lo demás.
    /// </summary>
    public sealed class PlayerInventory : NetworkBehaviour
    {
        [SerializeField] PlayerAvatar avatar;
        [SerializeField] LootSettings settings;

        readonly NetworkVariable<Inventory> items = new NetworkVariable<Inventory>(default, NetworkVariableReadPermission.Owner);

        InputAction[] slotActions;

        public Inventory Items => items.Value;
        public LootSettings Settings => settings;

        /// <summary>Espacios que le da el traje.</summary>
        public int Slots => avatar.Suit.Slots;

        /// <summary>De los objetos y el cuerpo.</summary>
        public int MaxWeight => avatar.Suit.MaxWeight;

        /// <summary>Lo que ocupa el cuerpo que lleva. 0 si no lleva ninguno.</summary>
        public int BodyWeight => Bodies.IsCarrying(OwnerClientId) ? Bodies.WeightFor(MaxWeight) : 0;

        /// <summary>Los objetos y el cuerpo.</summary>
        public int TotalWeight => items.Value.Weight(settings) + BodyWeight;

        /// <summary>Por qué no se ha podido hacer algo, o que se ha guardado un tesoro. Solo en el propietario.</summary>
        public event Action<ActionNotice> Noticed;

        /// <summary>Lo que se le ha caído al coger un cuerpo. Solo en el propietario.</summary>
        public event Action<Inventory> CargoDropped;

        /// <summary>La respuesta del anfitrión al cocinar: la receta y si ha salido. Solo en el propietario.</summary>
        public event Action<int, bool> Cooked;

        Bodies Bodies => avatar.Crew.Bodies;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                items.Value = avatar.InitialState.Items;
            }

            if (IsOwner)
            {
                slotActions = new InputAction[Inventory.SlotCount];
                for (var i = 0; i < slotActions.Length; i++)
                {
                    slotActions[i] = InputSystem.actions.FindAction($"Player/Slot{i + 1}");
                    slotActions[i].performed += OnSlotPressed;
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner)
            {
                foreach (var action in slotActions)
                {
                    action.performed -= OnSlotPressed;
                }
            }
        }

        void OnSlotPressed(InputAction.CallbackContext context)
        {
            var slot = Array.IndexOf(slotActions, context.action);
            if (!avatar.IsAlive || !TryFindUsable(slot, out var item) || IsRepeatedMeal(item))
            {
                return;
            }

            if (FindRefusal(item, transform.position) is ActionNotice refusal)
            {
                Noticed?.Invoke(refusal);
            }
            else
            {
                UseSlotRpc((byte)slot);
            }
        }

        /// <summary>Cuántos caben de estos, con lo que ya lleva.</summary>
        /// <param name="block">Si no caben todos, el motivo.</param>
        public int RoomFor(ItemStack stack, out PickupBlock block) =>
            items.Value.RoomFor(stack, settings, Slots, MaxWeight - BodyWeight, out block);

        // Las bombonas y lo cocinado.
        bool TryFindUsable(int slot, out LootItem item)
        {
            var stack = items.Value[slot];
            item = settings.Items[stack.Item];
            return !stack.IsEmpty && (item.OxygenShare > 0f || item.Effect != ItemEffect.None);
        }

        // La segunda pulsación seguida: no gasta nada ni avisa.
        bool IsRepeatedMeal(LootItem item) =>
            (item.Effect == ItemEffect.Swim || item.Effect == ItemEffect.Resistance)
            && PlayerEffects.HasJustBegun(avatar.Effects.SecondsLeft(item.Effect), item.EffectTime);

        /// <summary>Por qué no se puede usar ahora. Null si se puede.</summary>
        ActionNotice? FindRefusal(LootItem item, Vector3 feet)
        {
            if (item.OxygenShare > 0f)
            {
                return avatar.Vitals.IsFull ? ActionNotice.OxygenFull : null;
            }

            if (item.Effect == ItemEffect.Bait)
            {
                return Water.IsInOpenWater(feet) ? null : ActionNotice.BaitInWater;
            }

            if (!Water.IsInWater(feet))
            {
                return ActionNotice.EatInWater;
            }

            return avatar.Effects.SecondsLeft(item.Effect) > item.EffectTime ? ActionNotice.LongerEffect : null;
        }

        /// <summary>Gasta la bombona, el plato o el cebo de este espacio.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void UseSlotRpc(byte slot)
        {
            if (!avatar.IsAlive || !TryFindUsable(slot, out var item) || IsRepeatedMeal(item)
                || FindRefusal(item, avatar.HostPosition).HasValue)
            {
                return;
            }

            var inventory = items.Value;
            inventory.RemoveOneAt(slot);
            items.Value = inventory;
            if (item.OxygenShare > 0f)
            {
                avatar.Vitals.AddOxygen(item.OxygenShare);
            }
            else if (item.Effect == ItemEffect.Bait)
            {
                avatar.Crew.Baits.Add(avatar.HostPosition + Vector3.up * (Water.EyeHeight / 2f), item.EffectTime);
            }
            else
            {
                avatar.Effects.Begin(item.Effect, item.EffectTime);
            }
        }

        // Cocina

        /// <summary>Lleva los ingredientes y le cabe el resultado.</summary>
        public bool CanCook(Recipe recipe) => TryCook(recipe, out _);

        bool TryCook(Recipe recipe, out Inventory result) =>
            items.Value.TryCook(recipe, settings, Slots, MaxWeight - BodyWeight, out result);

        /// <summary>Al terminar de cocinar: cambia los ingredientes por el resultado, de una vez.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void CookRpc(byte recipe)
        {
            var vessel = avatar.Crew.Vessel;
            if (!avatar.IsAlive || !avatar.IsAboard || recipe >= settings.Recipes.Count || !vessel.HasStation(Station.Kitchen)
                || !IsWithinReach(vessel.PointOf(Station.Kitchen), settings.CookReach))
            {
                return;
            }

            var isDone = TryCook(settings.Recipes[recipe], out var inventory);
            if (isDone)
            {
                items.Value = inventory;
            }

            CookedRpc(recipe, isDone);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void CookedRpc(byte recipe, bool isDone) => Cooked?.Invoke(recipe, isDone);

        /// <summary>Solo en el anfitrión. Le da uno de estos.</summary>
        /// <returns>Falso si no le cabe.</returns>
        public bool TryGive(int item)
        {
            var inventory = items.Value;
            if (inventory.Add(new ItemStack(item, 1), settings, Slots, MaxWeight - BodyWeight) == 0)
            {
                return false;
            }

            items.Value = inventory;
            return true;
        }

        /// <summary>El arpón no puede disparar porque no le cabe lo que pesque.</summary>
        public void WarnNoRoomForTuna() => Noticed?.Invoke(ActionNotice.NoRoomForTuna);

        /// <summary>Solo en el anfitrión. Lo vacía y devuelve lo que había.</summary>
        public Inventory TakeAll()
        {
            var taken = items.Value;
            items.Value = default;
            return taken;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void PickUpRpc(ushort id)
        {
            if (!avatar.IsAlive)
            {
                return;
            }

            var loot = avatar.Crew.Loot;
            if (!loot.TryFind(id, out var entry))
            {
                PickUpFailedRpc();
                return;
            }

            if (!IsWithinReach(entry.Position))
            {
                return;
            }

            var inventory = items.Value;
            var added = inventory.Add(entry.Stack, settings, Slots, MaxWeight - BodyWeight);
            if (added > 0)
            {
                items.Value = inventory;
                loot.Take(id, added);
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void PickUpFailedRpc() => Noticed?.Invoke(ActionNotice.AlreadyTaken);

        /// <summary>Se carga el cuerpo a la espalda. Fuera, lo que ya no puede llevar cae a su alrededor; a bordo no cae nada.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void CarryBodyRpc(ushort id)
        {
            if (!avatar.IsAlive || !avatar.Crew.Dive.IsDiveActive || Bodies.IsCarrying(OwnerClientId))
            {
                return;
            }

            if (!Bodies.TryFind(id, out var body) || body.IsCarried)
            {
                PickUpFailedRpc();
                return;
            }

            if (Vessel.IsInCabin(body.Position) != avatar.IsAboard || !IsWithinReach(body.Center))
            {
                return;
            }

            Bodies.Carry(id, OwnerClientId);
            if (avatar.IsAboard)
            {
                return;
            }

            var inventory = items.Value;
            var dropped = inventory.TakeExcess(MaxWeight - Bodies.WeightFor(MaxWeight), settings);
            if (!dropped.Equals(default))
            {
                items.Value = inventory;
                avatar.Crew.Loot.Drop(avatar.HostPosition + Vector3.up * (Water.EyeHeight / 2f), dropped);
                CargoDroppedRpc(dropped);
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void CargoDroppedRpc(Inventory dropped) => CargoDropped?.Invoke(dropped);

        /// <summary>Deja el cuerpo que lleva. No durante el cruce: soltado fuera, se perdería al cambiar de fosa.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void PutDownBodyRpc()
        {
            if (avatar.IsAlive && !avatar.Crew.Dive.IsCrossing)
            {
                Bodies.PutDown(avatar);
            }
        }

        /// <summary>Un tesoro o una rueda al baúl: lo elige <see cref="Trunk"/>.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void DepositRpc()
        {
            var trunk = avatar.Crew.Trunk;
            if (!avatar.IsAlive || !avatar.IsAboard || !IsWithinReach(avatar.Crew.Vessel.ToCabin(trunk.Position)))
            {
                return;
            }

            var inventory = items.Value;
            if (!trunk.TryDeposit(ref inventory, out var item))
            {
                return;
            }

            items.Value = inventory;
            if (item == LootSettings.Treasure)
            {
                TreasureStoredRpc();
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void TreasureStoredRpc() => Noticed?.Invoke(ActionNotice.TreasureStored);

        /// <summary>Solo en el anfitrión. Ve al jugador con retraso: de ahí el margen.</summary>
        public bool IsWithinReach(Vector3 target) => IsWithinReach(target, settings.HoldReach);

        bool IsWithinReach(Vector3 target, float reach)
        {
            var eyes = avatar.HostPosition + Vector3.up * Water.EyeHeight;
            return Vector3.Distance(eyes, target) <= reach + avatar.Crew.Vessel.Settings.LatencyMargin;
        }
    }
}
