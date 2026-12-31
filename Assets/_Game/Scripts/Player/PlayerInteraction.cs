using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Submarine.Loot;
using Submarine.Piloting;
using Submarine.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Submarine.Player
{
    /// <summary>
    /// La tecla E del propietario: qué haría ahora y la petición al pulsarla o al mantenerla. Decide el anfitrión.
    /// También los clics en el periscopio, en el panel de energía y en las averías, que no compiten con ella.
    /// </summary>
    public sealed class PlayerInteraction : NetworkBehaviour
    {
        // Producto escalar entre la mirada y el objetivo: unos 25°.
        const float MinAim = 0.9f;

        [SerializeField] PlayerAvatar avatar;
        [SerializeField] PlayerInventory inventory;
        [SerializeField] DiverSettings settings;

        [Tooltip("Capas que tapan un objeto del mundo.")]
        [SerializeField] LayerMask obstacles;

        InputAction interactAction, energyAddAction, energyRemoveAction;

        const int NoRecipe = -1;

        // Segundos que lleva cocinando.
        float cookingTime;

        // Uno por pulsación. Null si no se mantiene nada.
        CancellationTokenSource hold;

        // Objeto apuntado o, al recogerlo, fijado. Nunca la vista, que se reutiliza. 0 si no hay.
        ushort targetId;

        // El clic que sigue pulsado empezó en una avería, con una herramienta. Si empezó en el panel, no repara.
        bool isPressOnFault;

        /// <summary>Qué hace ahora la tecla E. Solo en el propietario.</summary>
        public Interaction Interaction { get; private set; }

        /// <summary>El objeto que se apunta o se recoge.</summary>
        public ItemStack TargetStack { get; private set; }

        /// <summary>El cuerpo que se apunta, se recoge o se reanima, o el que ya se lleva si la tecla lo deja o impide coger otro.</summary>
        public BodyEntry TargetBody { get; private set; }

        /// <summary>Al coger un cuerpo se le caerá algo. A bordo, nunca.</summary>
        public bool WillDropCargo => !Vessel.IsInCabin(transform.position)
            && inventory.Items.Weight(LootSettings) > inventory.MaxWeight - Bodies.WeightFor(inventory.MaxWeight);

        /// <summary>El asiento libre u ocupado que tiene al lado. Null si hace otra cosa.</summary>
        public Seat TargetSeat { get; private set; }

        /// <summary>La herramienta de su hueco. Solo vale si la tecla la coge, la cambia o la deja, o si la tiene otro.</summary>
        public Tool TargetTool { get; private set; }

        /// <summary>De 0 a 1, al recoger un objeto y al coger, dejar o reanimar un cuerpo.</summary>
        public float HoldProgress { get; private set; }
        public bool IsDepositing { get; private set; }

        /// <summary>La pantalla abierta de este jugador. Mientras tanto no hay otra interacción.</summary>
        public OpenPanel Panel { get; private set; }

        /// <summary>Índice de <see cref="LootSettings.Recipes"/>, o -1 si no cocina.</summary>
        public int CookingRecipe { get; private set; } = NoRecipe;

        /// <summary>De 0 a 1.</summary>
        public float CookingProgress => CookingRecipe == NoRecipe ? 0f : cookingTime / LootSettings.CookTime;

        /// <summary>Solo en el propietario.</summary>
        public event Action<ActionNotice> ActionNoticeRaised;

        Passages Passages => avatar.Crew.Passages;
        LootField Loot => avatar.Crew.Loot;
        Trunk Trunk => avatar.Crew.Trunk;
        Store Store => avatar.Crew.Store;
        Bodies Bodies => avatar.Crew.Bodies;
        Defibrillator Defibrillator => avatar.Crew.Defibrillator;
        Repairs Repairs => avatar.Crew.Repairs;
        EnergyPanel EnergyPanel => avatar.Crew.EnergyPanel;
        bool IsDiveActive => avatar.Crew.Dive.IsDiveActive;
        LootSettings LootSettings => inventory.Settings;
        Vessel Vessel => avatar.Crew.Vessel;

        public override void OnNetworkSpawn()
        {
            // En los demás equipos no hay nada que hacer.
            enabled = IsOwner;
            if (IsOwner)
            {
                interactAction = InputSystem.actions.FindAction("Player/Interact");
                energyAddAction = InputSystem.actions.FindAction("Player/EnergyAdd");
                energyRemoveAction = InputSystem.actions.FindAction("Player/EnergyRemove");
                inventory.Noticed += Warn;
                avatar.Crew.Dive.NoticeReceived += OnDiveNotice;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner)
            {
                // Al salir no se avisa al desfibrilador: el anfitrión ya nota que se ha ido.
                Interaction = Interaction.None;
                CancelHold();
                EnergyPanel.ClearAim();
                Repairs.ClearAim();
                inventory.Noticed -= Warn;
                avatar.Crew.Dive.NoticeReceived -= OnDiveNotice;
            }
        }

        // Cada fotograma: depende de hacia dónde se mira. En pausa la tecla no responde.
        void Update()
        {
            // El submarino puede tardar más que el avatar en aparecer en la red.
            if (!IsSpawned || !Passages.IsSpawned)
            {
                return;
            }

            EnergyPanel.ClearAim();
            Repairs.ClearAim();
            UpdateInteraction();

            // Siempre: así morir, la pausa, mantener E, sentarse o una pantalla sueltan la reparación sin tratarlos uno a uno.
            Repairs.ShareUse(FindUsedSite());
        }

        void UpdateInteraction()
        {
            // Tras una destrucción quedan vivos.
            if (!avatar.IsAlive || avatar.Crew.Match.Info.Phase == MatchPhase.Ended)
            {
                CancelHold();
                ClosePanel();
                ClearTarget();
                Interaction = Interaction.None;
                Loot.Highlight(0);
                return;
            }

            if (hold != null)
            {
                if (ShouldStopHold())
                {
                    CancelHold();
                }

                return;
            }

            CheckPanel();
            UpdateCooking();
            ClearTarget();
            Interaction = Panel == OpenPanel.None ? FindInteraction() : Interaction.None;
            Loot.Highlight(targetId);
            if (interactAction.WasPressedThisFrame())
            {
                Interact();
            }

            // Si acaba de empezar a mantener la tecla, ya no.
            if (hold == null)
            {
                UseWall();
            }
        }

        // Las pantallas se cierran solas aquí y, si muere, en UpdateInteraction. La cocina sigue con la inmersión.
        void CheckPanel()
        {
            if (Panel == OpenPanel.None)
            {
                return;
            }

            if (Panel == OpenPanel.Kitchen)
            {
                if (IsOutOfReach(Vessel.PointOf(Station.Kitchen), LootSettings.CookReach))
                {
                    ClosePanel();
                }
            }
            else if (IsDiveActive)
            {
                if (Panel == OpenPanel.Suits)
                {
                    Warn(ActionNotice.SuitsClosed);
                }

                ClosePanel();
            }
            else if (IsOutOfHoldReach(Panel == OpenPanel.Store ? Store.Position : Vessel.PointOf(Station.Suits)))
            {
                ClosePanel();
            }
        }

        // Cerrar la pantalla lo cancela. El anfitrión comprueba el inventario al terminar.
        void UpdateCooking()
        {
            if (CookingRecipe == NoRecipe)
            {
                return;
            }

            cookingTime += Time.deltaTime;
            if (cookingTime >= LootSettings.CookTime)
            {
                inventory.CookRpc((byte)CookingRecipe);
                CookingRecipe = NoRecipe;
            }
        }

        // El periscopio, el panel de energía o una avería: no se pueden mirar a la vez.
        // En pausa las acciones están desactivadas: tampoco se resalta la fila.
        void UseWall()
        {
            if (avatar.IsAtPeriscope && energyRemoveAction.WasPressedThisFrame())
            {
                Vessel.PeriscopeSeat.LeaveRpc();
                return;
            }

            if (Panel != OpenPanel.None || !energyAddAction.enabled || !Vessel.IsInCabin(transform.position)
                || Vessel.FindSeat(OwnerClientId) != null)
            {
                return;
            }

            if (Interaction == Interaction.UsePeriscope && energyAddAction.WasPressedThisFrame())
            {
                Vessel.PeriscopeSeat.RequestRpc();
                return;
            }

            EnergyPanel.Aim(avatar.Eyes, avatar.LookRotation);
            if (EnergyPanel.Aimed is EnergySystem system)
            {
                ChangeEnergy(system);
                return;
            }

            Repairs.Aim(avatar.Eyes, avatar.LookRotation);
            if (Repairs.Aimed != Repairs.NoSite && energyAddAction.WasPressedThisFrame()
                && Repairs.TryFindHeld(OwnerClientId, out var tool))
            {
                isPressOnFault = true;
                Repairs.Press(tool);
            }
        }

        // La avería sobre la que mantiene el clic. Si la vista se desvía y vuelve sin soltarlo, sigue.
        int FindUsedSite()
        {
            if (!energyAddAction.IsPressed())
            {
                isPressOnFault = false;
            }

            return isPressOnFault && Repairs.TryFindHeld(OwnerClientId, out _) ? Repairs.Aimed : Repairs.NoSite;
        }

        void ChangeEnergy(EnergySystem system)
        {
            // Con los dos a la vez, solo el izquierdo.
            if (energyAddAction.WasPressedThisFrame())
            {
                EnergyPanel.ChangeRpc(system, isAdding: true);
            }
            else if (energyRemoveAction.WasPressedThisFrame())
            {
                EnergyPanel.ChangeRpc(system, isAdding: false);
            }
        }

        void ClearTarget()
        {
            targetId = 0;
            TargetStack = default;
            TargetBody = default;
            TargetSeat = null;
            TargetTool = default;
        }

        Interaction FindInteraction()
        {
            // A bordo con un cuerpo encima, la tecla solo lo deja.
            var isCarrying = Bodies.TryFindCarried(OwnerClientId, out var carried);
            if (isCarrying && Vessel.IsInCabin(transform.position))
            {
                return PreparePutDown(carried);
            }

            if (Vessel.FindSeat(OwnerClientId) != null)
            {
                return Interaction.StandUp;
            }

            var found = FindAimed();
            if (found == Interaction.None)
            {
                found = FindNearby();
            }

            if (found == Interaction.CarryBody && isCarrying)
            {
                TargetBody = carried;
                return Interaction.AlreadyCarrying;
            }

            return found == Interaction.None && isCarrying ? PreparePutDown(carried) : found;
        }

        Interaction PreparePutDown(BodyEntry carried)
        {
            TargetBody = carried;
            return Interaction.PutDownBody;
        }

        // Gana lo que esté más cerca del centro de la vista.
        Interaction FindAimed()
        {
            var feet = transform.position;
            var eyes = avatar.Eyes;
            var bestAim = MinAim;
            if (Vessel.IsInCabin(feet))
            {
                // Los tabiques tapan lo de las otras salas.
                var inside = IsBestVisibleAim(eyes, Passages.FindDoorInside(eyes), settings.PassageRange, ref bestAim)
                    ? FindExit()
                    : Interaction.None;
                if (IsBestVisibleAim(eyes, FindTrunk(), LootSettings.Reach, ref bestAim))
                {
                    inside = FindTrunkUse();
                }

                if (Vessel.HasStation(Station.Suits)
                    && IsBestVisibleAim(eyes, Vessel.PointOf(Station.Suits), LootSettings.Reach, ref bestAim))
                {
                    inside = IsDiveActive ? Interaction.SuitsClosed : Interaction.OpenSuits;
                }

                if (Vessel.HasStation(Station.Kitchen)
                    && IsBestVisibleAim(eyes, Vessel.PointOf(Station.Kitchen), LootSettings.Reach, ref bestAim))
                {
                    inside = Interaction.OpenKitchen;
                }

                if (Vessel.HasStation(Station.Periscope)
                    && IsBestVisibleAim(eyes, Vessel.PointOf(Station.Periscope), Vessel.Settings.PeriscopeRange, ref bestAim))
                {
                    TargetSeat = Vessel.PeriscopeSeat;
                    inside = TargetSeat.OccupantId == Seat.Nobody ? Interaction.UsePeriscope : Interaction.PeriscopeTaken;
                }

                if (TryAimTool(eyes, ref bestAim))
                {
                    inside = FindToolUse();
                }

                // Los últimos: en empate gana el cuerpo. Antes, los que se pueden reanimar: otro no debe taparlos.
                var isBodyAimed = TryAimCabinBody(eyes, canRevive: true, ref bestAim) || TryAimCabinBody(eyes, canRevive: false, ref bestAim);
                return isBodyAimed ? FindBodyUse() : inside;
            }

            var isInWater = Water.IsInWater(feet);
            var aimed = Interaction.None;
            if (isInWater && Passages.IsOnDoorSide(eyes)
                && IsBestAim(eyes, Passages.FindDoorOutside(eyes), settings.PassageRange, ref bestAim))
            {
                aimed = Interaction.EnterFromWater;
            }

            if (Passages.HasLadder && IsBestAim(eyes, Passages.FindLadder(eyes), settings.PassageRange, ref bestAim))
            {
                aimed = isInWater ? Interaction.ClimbLadder : Interaction.DescendLadder;
            }

            if (isInWater && Passages.TryFindBaseDoor(eyes, out var baseDoor)
                && IsBestAim(eyes, baseDoor, settings.PassageRange, ref bestAim))
            {
                aimed = WorldInteriors.IsInside(feet) ? Interaction.LeaveBase : Interaction.EnterBase;
            }

            if (!isInWater && IsBestAim(eyes, Store.Position, LootSettings.Reach, ref bestAim))
            {
                aimed = IsDiveActive ? Interaction.StoreClosed : Interaction.OpenStore;
            }

            if (TryAimLoot(eyes, ref bestAim))
            {
                aimed = Interaction.PickUp;
            }

            // Los últimos: en empate gana el cuerpo, y lo que ha caído en su mismo punto no impide cogerlo.
            return TryAimBody(eyes, ref bestAim) ? Interaction.CarryBody : aimed;
        }

        // Los huecos del soporte, con la herramienta o sin ella.
        bool TryAimTool(Vector3 eyes, ref float bestAim)
        {
            var isAimed = false;
            for (var i = 0; i < Repairs.ToolCount; i++)
            {
                var tool = (Tool)i;
                if (IsBestVisibleAim(eyes, Repairs.PointOf(tool), Repairs.Range, ref bestAim))
                {
                    isAimed = true;
                    TargetTool = tool;
                }
            }

            return isAimed;
        }

        Interaction FindToolUse()
        {
            var holderId = Repairs.HolderOf(TargetTool);
            if (holderId == OwnerClientId)
            {
                return Interaction.ReturnTool;
            }

            if (holderId != Seat.Nobody)
            {
                return Interaction.ToolTaken;
            }

            return Repairs.TryFindHeld(OwnerClientId, out _) ? Interaction.SwapTool : Interaction.TakeTool;
        }

        bool TryAimLoot(Vector3 eyes, ref float bestAim)
        {
            for (var i = 0; i < Loot.Count; i++)
            {
                var entry = Loot[i];
                if (IsBestVisibleAim(eyes, entry.Position, LootSettings.Reach, ref bestAim))
                {
                    targetId = entry.Id;
                    TargetStack = entry.Stack;
                }
            }

            return targetId != 0;
        }

        // Los de fuera, que no lleve nadie.
        bool TryAimBody(Vector3 eyes, ref float bestAim)
        {
            if (!IsDiveActive)
            {
                return false;
            }

            var isAimed = false;
            for (var i = 0; i < Bodies.Count; i++)
            {
                var body = Bodies[i];
                if (!body.IsCarried && !Vessel.IsInCabin(body.Position)
                    && IsBestVisibleAim(eyes, body.Center, LootSettings.Reach, ref bestAim))
                {
                    isAimed = true;
                    targetId = 0;
                    TargetStack = default;
                    TargetBody = body;
                }
            }

            return isAimed;
        }

        // Los tendidos a bordo.
        bool TryAimCabinBody(Vector3 eyes, bool canRevive, ref float bestAim)
        {
            var isAimed = false;
            for (var i = 0; i < Bodies.Count; i++)
            {
                var body = Bodies[i];
                if (!body.IsCarried && Vessel.IsInCabin(body.Position) && Defibrillator.CanRevive(body) == canRevive
                    && IsBestVisibleAim(eyes, body.Center, LootSettings.Reach, ref bestAim))
                {
                    isAimed = true;
                    TargetBody = body;
                }
            }

            return isAimed;
        }

        Interaction FindBodyUse()
        {
            if (!Defibrillator.CanRevive(TargetBody))
            {
                return Interaction.CarryBody;
            }

            return Defibrillator.IsInUse ? Interaction.DefibrillatorInUse : Interaction.Revive;
        }

        // A esa distancia y sin nada delante.
        bool IsBestVisibleAim(Vector3 eyes, Vector3 target, float range, ref float bestAim)
        {
            var aim = bestAim;
            if (!IsBestAim(eyes, target, range, ref aim)
                || Physics.Linecast(eyes, target, obstacles, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            bestAim = aim;
            return true;
        }

        bool IsBestAim(Vector3 eyes, Vector3 target, float range, ref float bestAim)
        {
            var offset = target - eyes;
            var aim = Vector3.Dot(avatar.LookRotation * Vector3.forward, offset.normalized);
            if (offset.magnitude > range || aim < bestAim)
            {
                return false;
            }

            bestAim = aim;
            return true;
        }

        // En la copia de la cabina, igual que los ojos.
        Vector3 FindTrunk() => Vessel.ToCabin(Trunk.Position);

        Interaction FindTrunkUse() => inventory.Items.CountCogs(LootSettings) > 0 ? Interaction.Deposit : Interaction.TrunkInfo;

        Interaction FindExit()
        {
            if (!Passages.CanDock())
            {
                return Interaction.ExitToWater;
            }

            return Passages.TryFindDockSpot(out _) ? Interaction.Disembark : Interaction.NoSpace;
        }

        // Asientos y embarque: basta con estar cerca.
        Interaction FindNearby()
        {
            var feet = transform.position;
            if (Vessel.IsInCabin(feet))
            {
                return FindSeatUse(feet);
            }

            return !Water.IsInWater(feet) && Passages.CanBoardFromDock(feet) ? Interaction.Board : Interaction.None;
        }

        // El más cercano.
        Interaction FindSeatUse(Vector3 feet)
        {
            var toPilot = Vector3.Distance(feet, Vessel.PilotSeat.Position);
            var toRadar = Vector3.Distance(feet, Vessel.RadarSeat.Position);
            if (Mathf.Min(toPilot, toRadar) > Vessel.Settings.InteractRange)
            {
                return Interaction.None;
            }

            var isPilotNearest = toPilot <= toRadar;
            TargetSeat = isPilotNearest ? Vessel.PilotSeat : Vessel.RadarSeat;
            if (TargetSeat.OccupantId != Seat.Nobody)
            {
                return Interaction.SeatTaken;
            }

            return isPilotNearest ? Interaction.Sit : Interaction.SitAtRadar;
        }

        void Interact()
        {
            switch (Interaction)
            {
                case Interaction.Board:
                case Interaction.EnterFromWater:
                    Passages.EnterRpc();
                    break;
                case Interaction.Disembark:
                    Passages.LeaveRpc();
                    break;
                case Interaction.ExitToWater:
                    LeaveToWater();
                    break;
                case Interaction.ClimbLadder:
                case Interaction.DescendLadder:
                    Passages.LadderRpc();
                    break;
                case Interaction.EnterBase:
                case Interaction.LeaveBase:
                    Passages.BaseDoorRpc(isEntering: Interaction == Interaction.EnterBase);
                    break;
                case Interaction.Sit:
                case Interaction.SitAtRadar:
                    TargetSeat.RequestRpc();
                    break;
                case Interaction.StandUp:
                    Vessel.FindSeat(OwnerClientId).LeaveRpc();
                    break;
                case Interaction.PickUp:
                    StartPickUp();
                    break;
                case Interaction.CarryBody:
                    StartHold(() => inventory.CarryBodyRpc(TargetBody.Id));
                    break;
                case Interaction.PutDownBody:
                    StartHold(inventory.PutDownBodyRpc);
                    break;
                case Interaction.Revive:
                    StartRevive();
                    break;
                case Interaction.Deposit:
                    StartDeposit();
                    break;
                case Interaction.OpenStore:
                    Panel = OpenPanel.Store;
                    break;
                case Interaction.OpenSuits:
                    Panel = OpenPanel.Suits;
                    break;
                case Interaction.OpenKitchen:
                    Panel = OpenPanel.Kitchen;
                    break;
                case Interaction.TakeTool:
                case Interaction.SwapTool:
                    Repairs.TakeRpc(TargetTool);
                    break;
                case Interaction.ReturnTool:
                    Repairs.ReturnRpc();
                    break;
                case Interaction.TrunkInfo:
                    if (inventory.Items.Weight(LootSettings) > 0)
                    {
                        Warn(ActionNotice.OnlyCargo);
                    }

                    break;
            }
        }

        public void ClosePanel()
        {
            Panel = OpenPanel.None;
            CookingRecipe = NoRecipe;
        }

        /// <summary>Con la cocina abierta. Mientras cocina, no hace nada.</summary>
        /// <param name="recipe">Índice de <see cref="LootSettings.Recipes"/>.</param>
        public void StartCooking(int recipe)
        {
            if (Panel == OpenPanel.Kitchen && CookingRecipe == NoRecipe)
            {
                CookingRecipe = recipe;
                cookingTime = 0f;
            }
        }

        void LeaveToWater()
        {
            if (Passages.TryFindWaterSpot(out _))
            {
                Passages.LeaveRpc();
            }
            else
            {
                Warn(ActionNotice.ExitBlocked);
            }
        }

        // Mantener la tecla. Al terminar o cancelar hay que soltarla para empezar otra vez.

        void StartPickUp()
        {
            var room = inventory.RoomFor(TargetStack, out var block);
            if (room == 0)
            {
                Warn(block);
                return;
            }

            StartHold(PickUp);
        }

        void PickUp()
        {
            // Si solo cabe una parte, el resto se queda y se explica igual.
            inventory.RoomFor(TargetStack, out var block);
            Warn(block);
            inventory.PickUpRpc(targetId);
        }

        void StartHold(Action onDone)
        {
            hold = new CancellationTokenSource();
            HoldAsync(onDone, hold.Token).Forget();
        }

        async UniTask HoldAsync(Action onDone, CancellationToken token)
        {
            for (var elapsed = 0f; elapsed < LootSettings.PickUpTime; elapsed += Time.deltaTime)
            {
                HoldProgress = elapsed / LootSettings.PickUpTime;
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            onDone();
            CancelHold();
        }

        void StartRevive()
        {
            hold = new CancellationTokenSource();
            Defibrillator.StartRpc(TargetBody.Id);
            ReviveAsync(hold.Token).Forget();
        }

        // El tiempo lo cuenta el anfitrión: aquí solo se enseña. Acaba al reanimar o si él lo anula.
        async UniTask ReviveAsync(CancellationToken token)
        {
            while (!Defibrillator.IsUsedBy(OwnerClientId))
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            while (Defibrillator.IsUsedBy(OwnerClientId))
            {
                HoldProgress = Defibrillator.Progress;
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            CancelHold();
        }

        void StartDeposit()
        {
            if (!Trunk.TryChoose(inventory.Items, out _))
            {
                WarnNotDeposited();
                return;
            }

            hold = new CancellationTokenSource();
            IsDepositing = true;
            DepositAsync(hold.Token).Forget();
        }

        async UniTask DepositAsync(CancellationToken token)
        {
            await WaitDepositAsync(token);
            while (Trunk.TryChoose(inventory.Items, out _))
            {
                inventory.DepositRpc();
                await WaitDepositAsync(token);
            }

            WarnNotDeposited();
            CancelHold();
        }

        UniTask WaitDepositAsync(CancellationToken token) =>
            UniTask.Delay(TimeSpan.FromSeconds(LootSettings.DepositInterval), cancellationToken: token);

        // Lo que sigue encima al terminar es porque no cabe.
        void WarnNotDeposited()
        {
            if (inventory.Items.CountOf(LootSettings.Treasure) > 0)
            {
                Warn(ActionNotice.TreasureNeedsRoom);
            }
            else if (inventory.Items.CountOf(LootSettings.Cog) > 0)
            {
                Warn(ActionNotice.TrunkFull);
            }
        }

        // En pausa la tecla cuenta como suelta.
        bool ShouldStopHold()
        {
            if (!interactAction.IsPressed())
            {
                return true;
            }

            // No cambia mientras se mantiene.
            switch (Interaction)
            {
                case Interaction.Deposit:
                    return IsOutOfHoldReach(FindTrunk());
                case Interaction.PutDownBody:
                    return !Bodies.IsCarrying(OwnerClientId);
                case Interaction.CarryBody:
                    return ShouldStopCarrying();
                case Interaction.Revive:
                    return ShouldStopReviving();
                default:
                    return ShouldStopPickUp();
            }
        }

        bool ShouldStopPickUp()
        {
            if (Loot.TryFind(targetId, out var entry))
            {
                return IsOutOfHoldReach(entry.Position);
            }

            Warn(ActionNotice.AlreadyTaken);
            return true;
        }

        bool ShouldStopCarrying()
        {
            // Si ha caducado, lo explica el aviso común.
            if (!Bodies.TryFind(TargetBody.Id, out var body))
            {
                return true;
            }

            if (body.IsCarried)
            {
                Warn(ActionNotice.AlreadyTaken);
                return true;
            }

            return IsOutOfHoldReach(body.Center);
        }

        bool ShouldStopReviving()
        {
            var isUsedByOther = Defibrillator.IsInUse && !Defibrillator.IsUsedBy(OwnerClientId);
            return isUsedByOther || !Bodies.TryFind(TargetBody.Id, out var body) || IsOutOfHoldReach(body.Center);
        }

        bool IsOutOfHoldReach(Vector3 target) => IsOutOfReach(target, LootSettings.HoldReach);

        bool IsOutOfReach(Vector3 target, float reach) => Vector3.Distance(avatar.Eyes, target) > reach;

        /// <summary>El único sitio que termina de mantener, por cualquier motivo. Lo que ya se ha pedido no se pierde.</summary>
        void CancelHold()
        {
            if (hold == null)
            {
                return;
            }

            hold.Cancel();
            hold.Dispose();
            hold = null;
            targetId = 0;
            HoldProgress = 0f;
            IsDepositing = false;

            // También si la reserva aún no ha llegado: el anfitrión puede tenerla ya.
            if (Interaction == Interaction.Revive)
            {
                Defibrillator.StopRpc();
            }
        }

        void OnDiveNotice(DiveNotice notice)
        {
            if (notice == DiveNotice.Ended)
            {
                CancelHold();
            }
        }

        // Avisos

        void Warn(PickupBlock block)
        {
            if (block != PickupBlock.None)
            {
                Warn(block == PickupBlock.NoSlots ? ActionNotice.NoSlots : ActionNotice.TooHeavy);
            }
        }

        void Warn(ActionNotice notice) => ActionNoticeRaised?.Invoke(notice);
    }
}
