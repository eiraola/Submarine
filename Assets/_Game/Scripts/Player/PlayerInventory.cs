using System;
using Submarine.Loot;
using Submarine.Piloting;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Submarine.Player
{
    /// <summary>
    /// Lo que lleva el jugador. Lo escribe el anfitrión y solo lo lee también su dueño, que pide recoger, depositar y usar.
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

        /// <summary>Lo que ocupa el cuerpo que lleva. 0 si no lleva ninguno.</summary>
        public int BodyWeight => Bodies.IsCarrying(OwnerClientId) ? Bodies.Weight : 0;

        /// <summary>Los objetos y el cuerpo.</summary>
        public int TotalWeight => items.Value.Weight(settings) + BodyWeight;

        /// <summary>Por qué no se ha podido hacer algo, o que se ha guardado un tesoro. Solo en el propietario.</summary>
        public event Action<ActionNotice> Noticed;

        /// <summary>Lo que se le ha caído al coger un cuerpo. Solo en el propietario.</summary>
        public event Action<Inventory> CargoDropped;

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
            if (!avatar.IsAlive || ShareInSlot(slot) == 0f)
            {
                return;
            }

            if (avatar.Vitals.IsFull)
            {
                Noticed?.Invoke(ActionNotice.OxygenFull);
            }
            else
            {
                UseSlotRpc((byte)slot);
            }
        }

        // 0 si no es una bombona.
        float ShareInSlot(int slot)
        {
            var stack = items.Value[slot];
            return stack.IsEmpty ? 0f : settings.Items[stack.Item].OxygenShare;
        }

        /// <summary>Gasta la bombona de este espacio.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void UseSlotRpc(byte slot)
        {
            var share = ShareInSlot(slot);
            if (!avatar.IsAlive || share == 0f || avatar.Vitals.IsFull)
            {
                return;
            }

            var inventory = items.Value;
            inventory.RemoveAt(slot);
            items.Value = inventory;
            avatar.Vitals.AddOxygen(share);
        }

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
            var added = inventory.Add(entry.Stack, settings, BodyWeight);
            if (added > 0)
            {
                items.Value = inventory;
                loot.Take(id, added);
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void PickUpFailedRpc() => Noticed?.Invoke(ActionNotice.AlreadyTaken);

        /// <summary>Se carga el cuerpo a la espalda. Lo que ya no puede llevar cae a su alrededor.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void CarryBodyRpc(ushort id)
        {
            if (!avatar.IsAlive || avatar.IsAboard || !avatar.Crew.Dive.IsDiveActive || Bodies.IsCarrying(OwnerClientId))
            {
                return;
            }

            if (!Bodies.TryFind(id, out var body) || body.IsCarried)
            {
                PickUpFailedRpc();
                return;
            }

            if (Vessel.IsInCabin(body.Position) || !IsWithinReach(body.Center))
            {
                return;
            }

            Bodies.Carry(id, OwnerClientId);
            var inventory = items.Value;
            var dropped = inventory.TakeExcess(settings.MaxWeight - Bodies.Weight, settings);
            if (!dropped.Equals(default))
            {
                items.Value = inventory;
                avatar.Crew.Loot.Drop(avatar.HostPosition + Vector3.up * (Water.EyeHeight / 2f), dropped);
                CargoDroppedRpc(dropped);
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void CargoDroppedRpc(Inventory dropped) => CargoDropped?.Invoke(dropped);

        /// <summary>Deja el cuerpo que lleva.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void PutDownBodyRpc()
        {
            if (avatar.IsAlive)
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
        public bool IsWithinReach(Vector3 target)
        {
            var eyes = avatar.HostPosition + Vector3.up * Water.EyeHeight;
            return Vector3.Distance(eyes, target) <= settings.HoldReach + avatar.Crew.Vessel.Settings.LatencyMargin;
        }
    }
}
