using Submarine.Loot;
using Submarine.Piloting;
using Submarine.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Submarine.UI
{
    /// <summary>
    /// Rellena la capa diveHud de MainMenu.uxml con lo que ve el jugador de este equipo. Sin reglas propias.
    /// La capa entera solo se ve en la sala: de eso se encarga <see cref="MainMenuScreen"/>.
    /// </summary>
    public sealed class DiveHud : MonoBehaviour
    {
        const string HiddenClass = "hidden";

        // En root: el USS oculta el inventario en los asientos y, al radarista, le aparta el HUD de su pantalla.
        const string PilotClass = "root--pilot";
        const string RadarClass = "root--radar";
        const string LowClass = "warning--low";
        const string ChangedClass = "energy--changed";

        const long RefreshMs = 100;
        const long NoticeMs = 5000;
        const float KmhPerMetersPerSecond = 3.6f;

        // Ningún valor real: obliga a escribir el primer texto.
        const int NotShown = int.MinValue;

        [SerializeField] UIDocument document;
        [SerializeField] NetworkManager networkManager;

        VisualElement background, pilotPanel, radarPanel, periscopePanel, periscopeFrame, roomScreen;
        Label hudDepth, diveNotice, energyHint, interactPrompt, pilotSpeed, pilotTurn, pilotVertical, pilotEngine,
            radarHeightLegend, periscopeView, periscopeKeys;
        IVisualElementScheduledItem refresh, noticeHide;
        HullReadout pilotHull;

        NetworkObject player;
        PlayerAvatar avatar;
        PlayerInteraction playerInteraction;
        Crew crew;
        DiveController dive;

        // Lo que hay escrito, para no crear otro texto si no cambia.
        int shownSpeed, shownTurn, shownVertical;

        // El límite es 0 si no se enseña.
        (int meters, float limit) shownDepth;
        (int level, int units, int demand, int change) shownEngine;
        (Interaction interaction, ulong occupant, ItemStack target, ushort body, bool willDrop, int cogs, bool isHolding,
            Tool tool, Tool heldTool, ulong toolHolder, bool canDock) shownPrompt;

        // Con nivel 0, el del panel de energía: es el que trae el UXML.
        (int level, FaultStep step, Tool? held, bool isUsing, int blows) shownHint;

        void OnEnable()
        {
            var root = document.rootVisualElement;
            background = root.Q("root");
            hudDepth = root.Q<Label>("hudDepth");
            diveNotice = root.Q<Label>("diveNotice");
            energyHint = root.Q<Label>("energyHint");
            interactPrompt = root.Q<Label>("interactPrompt");
            pilotPanel = root.Q("pilotPanel");
            radarPanel = root.Q("radarPanel");
            periscopePanel = root.Q("periscopePanel");
            periscopeView = root.Q<Label>("periscopeView");
            periscopeKeys = root.Q<Label>("periscopeKeys");
            periscopeFrame = root.Q("periscopeFrame");
            radarHeightLegend = root.Q<Label>("radarHeightLegend");
            pilotSpeed = root.Q<Label>("pilotSpeed");
            pilotTurn = root.Q<Label>("pilotTurn");
            pilotVertical = root.Q<Label>("pilotVertical");
            pilotEngine = root.Q<Label>("pilotEngine");
            roomScreen = root.Q("roomScreen");
            pilotHull = new HullReadout(root.Q<Label>("pilotHullText"), root.Q("pilotHullFill"), root.Q<Label>("pilotHullLost"));

            shownDepth = (NotShown, 0f);
            shownSpeed = shownTurn = shownVertical = NotShown;
            shownEngine = default;
            shownHint = default;
            noticeHide = diveNotice.schedule.Execute(() => SetVisible(diveNotice, false));

            // El estado del submarino llega unas 10 veces por segundo.
            refresh = hudDepth.schedule.Execute(Refresh).Every(RefreshMs);
        }

        void OnDisable()
        {
            refresh.Pause();
            SetPlayer(null);
        }

        void Refresh()
        {
            var current = networkManager.IsConnectedClient ? networkManager.LocalClient.PlayerObject : null;
            if (current != player)
            {
                SetPlayer(current);
            }

            // Un avatar destruido cuenta como ninguno. Al terminar la partida solo queda endScreen.
            if (player == null || crew.Match.Info.Phase == MatchPhase.Ended)
            {
                HideAll();
                return;
            }

            var state = crew.Vessel.State;
            ShowDepth(state.Depth, crew.Hull.IsNearLimit ? crew.Vessel.MaxDepth : 0f);
            ShowPrompt();

            ShowHint();

            // También sin mirar al piloto: al sentarse no se resalta un golpe de hace rato.
            pilotHull.Refresh(crew.Hull);

            var seat = crew.Vessel.FindSeat(avatar.OwnerClientId);
            var viewSeat = crew.Observed == null ? seat : crew.Vessel.FindSeat(crew.Observed.OwnerClientId);
            ShowSeat(seat, viewSeat);
            ShowPeriscope(crew.IsPeriscopeView);
            ShowSeatLayout(viewSeat);
            if (viewSeat == crew.Vessel.PilotSeat)
            {
                ShowMotion(state.Motion);
                ShowEngine();
            }
        }

        void SetPlayer(NetworkObject newPlayer)
        {
            // Aunque el submarino ya se haya destruido, la suscripción se quita igual.
            if (dive is not null)
            {
                dive.NoticeReceived -= ShowNotice;
            }

            player = newPlayer;
            avatar = null;
            playerInteraction = null;
            crew = null;
            dive = null;
            pilotHull.Forget();
            HideAll();
            if (player != null)
            {
                avatar = player.GetComponent<PlayerAvatar>();
                playerInteraction = player.GetComponent<PlayerInteraction>();
                crew = avatar.Crew;
                dive = crew.Dive;
                radarHeightLegend.text = RadarScreenText.HeightLegend(crew.Radar.Settings.MetersPerUnit);
                dive.NoticeReceived += ShowNotice;
            }
        }

        void HideAll()
        {
            SetVisible(hudDepth, false);
            SetVisible(diveNotice, false);
            SetVisible(energyHint, false);
            SetVisible(interactPrompt, false);
            ShowSeat(null, null);
            ShowPeriscope(false);
            ShowSeatLayout(null);
        }

        /// <param name="limit">0 si aún está lejos.</param>
        void ShowDepth(float depth, float limit)
        {
            var current = (DiveHudText.RoundDepth(depth), limit);
            if (current != shownDepth)
            {
                shownDepth = current;
                hudDepth.text = limit > 0f
                    ? DiveHudText.DepthNearLimit(shownDepth.meters, limit)
                    : DiveHudText.Depth(shownDepth.meters);
                hudDepth.EnableInClassList(LowClass, limit > 0f);
            }

            SetVisible(hudDepth, true);
        }

        void ShowPrompt()
        {
            var interaction = playerInteraction.Interaction;
            var isHolding = playerInteraction.IsDepositing || playerInteraction.HoldProgress > 0f;
            var seat = playerInteraction.TargetSeat;
            var occupant = seat == null ? Seat.Nobody : seat.OccupantId;
            var willDrop = interaction == Interaction.CarryBody && playerInteraction.WillDropCargo;
            var tool = playerInteraction.TargetTool;
            crew.Repairs.TryFindHeld(avatar.OwnerClientId, out var heldTool);
            var canDock = interaction == Interaction.StandUp
                && crew.Vessel.PilotSeat.OccupantId == avatar.OwnerClientId
                && crew.Vessel.CanReturnToDock();
            var prompt = (interaction, occupant, playerInteraction.TargetStack, playerInteraction.TargetBody.Id, willDrop,
                crew.Trunk.Cogs, isHolding, tool, heldTool, crew.Repairs.HolderOf(tool), canDock);
            if (!prompt.Equals(shownPrompt))
            {
                shownPrompt = prompt;
                interactPrompt.text = canDock ? DiveHudText.PilotDock : WritePrompt(interaction, isHolding, heldTool);
            }

            var isPaused = !roomScreen.ClassListContains(HiddenClass);

            // Con el periscopio, las teclas están en su panel.
            SetVisible(interactPrompt, interaction != Interaction.None && !isPaused && !crew.IsPeriscopeView);
        }

        // No se mira nada cuando los clics no valen: sentado, muerto, en la pausa o manteniendo E.
        void ShowHint()
        {
            var site = crew.Repairs.Aimed;
            var isFaultAimed = site != Repairs.NoSite;
            SetVisible(energyHint, isFaultAimed || crew.EnergyPanel.Aimed.HasValue);
            if (energyHint.ClassListContains(HiddenClass))
            {
                return;
            }

            var fault = isFaultAimed ? crew.Hull.FaultAt(site) : default;
            var maxBlows = crew.Hull.Settings.HammerBlows;
            var blows = Mathf.RoundToInt(fault.Progress * maxBlows);
            Tool? held = null;
            var isUsing = false;
            if (isFaultAimed && crew.Repairs.TryFindHeld(avatar.OwnerClientId, out var tool))
            {
                held = tool;
                isUsing = crew.Repairs.IsUsing(tool);
            }

            var hint = (fault.Level, fault.Step, held, isUsing, blows);
            if (!hint.Equals(shownHint))
            {
                shownHint = hint;
                energyHint.text = isFaultAimed ? RepairText.Repair(fault, held, isUsing, blows, maxBlows) : EnergyText.Hint;
            }
        }

        /// <param name="heldTool">Solo cuenta si se cambia por otra.</param>
        string WritePrompt(Interaction interaction, bool isHolding, Tool heldTool)
        {
            var trunk = crew.Trunk;
            switch (interaction)
            {
                case Interaction.PickUp:
                    var target = playerInteraction.TargetStack;
                    var itemName = avatar.Inventory.Settings.Items[target.Item].Name;
                    return ExpeditionHudText.PickUp(ExpeditionHudText.Item(itemName, target.Count), isHolding);
                case Interaction.CarryBody:
                    return ExpeditionHudText.CarryBody(TargetBodyName, playerInteraction.WillDropCargo, isHolding);
                case Interaction.AlreadyCarrying:
                    return ExpeditionHudText.AlreadyCarrying(TargetBodyName);
                case Interaction.PutDownBody:
                    return ExpeditionHudText.PutDownBody(TargetBodyName, isHolding);
                case Interaction.Revive:
                    return ExpeditionHudText.Revive(TargetBodyName, isHolding);
                case Interaction.Deposit:
                    return ExpeditionHudText.Deposit(trunk.Cogs, trunk.Capacity, isHolding);
                case Interaction.TrunkInfo:
                    return ExpeditionHudText.Trunk(trunk.Cogs, trunk.Capacity);
                case Interaction.SeatTaken:
                    return DiveHudText.SeatTaken(crew.NameOf(playerInteraction.TargetSeat));
                case Interaction.PeriscopeTaken:
                    return DiveHudText.PeriscopeTaken(crew.NameOf(playerInteraction.TargetSeat));
                case Interaction.TakeTool:
                    return RepairText.TakeTool(playerInteraction.TargetTool);
                case Interaction.SwapTool:
                    return RepairText.SwapTool(heldTool, playerInteraction.TargetTool);
                case Interaction.ReturnTool:
                    return RepairText.ReturnTool(playerInteraction.TargetTool);
                case Interaction.ToolTaken:
                    return RepairText.ToolTaken(ToolHolderName);
                default:
                    return DiveHudText.Prompt(interaction);
            }
        }

        // Quien acaba de entrar puede recibir la herramienta antes que a su portador.
        string ToolHolderName
        {
            get
            {
                var holder = crew.FindAvatar(crew.Repairs.HolderOf(playerInteraction.TargetTool));
                return holder == null ? string.Empty : holder.PlayerName;
            }
        }

        string TargetBodyName => playerInteraction.TargetBody.Name.ToString();

        /// <param name="seat">El que ocupa este jugador, o null.</param>
        /// <param name="viewSeat">El de quien pone la vista, o null. El panel del piloto lo ve también su espectador.</param>
        void ShowSeat(Seat seat, Seat viewSeat)
        {
            var isPilot = viewSeat != null && viewSeat == crew.Vessel.PilotSeat;
            var isOperator = seat != null && seat == crew.Vessel.RadarSeat;
            SetVisible(pilotPanel, isPilot);
            SetVisible(radarPanel, isOperator);
        }

        void ShowPeriscope(bool isShown)
        {
            SetVisible(periscopeFrame, isShown);
            SetVisible(periscopePanel, isShown);
            if (isShown)
            {
                // Textos fijos: escribir el mismo no vuelve a maquetar.
                periscopeView.text = DiveHudText.PeriscopeView(avatar.IsPeriscopeBelow);
                periscopeKeys.text = DiveHudText.PeriscopeKeys(avatar.IsPeriscopeBelow);
            }
        }

        /// <summary>Adapta el HUD al asiento, también a quien mira por los ojos de otro.</summary>
        /// <param name="seat">El de quien pone la vista, o null.</param>
        void ShowSeatLayout(Seat seat)
        {
            background.EnableInClassList(PilotClass, seat != null && seat == crew.Vessel.PilotSeat);
            background.EnableInClassList(RadarClass, seat != null && seat == crew.Vessel.RadarSeat);
        }

        void ShowMotion(VesselMotion motion)
        {
            var speed = DiveHudText.RoundSpeed(motion.Forward * KmhPerMetersPerSecond);
            if (speed != shownSpeed)
            {
                shownSpeed = speed;
                pilotSpeed.text = DiveHudText.Speed(speed);
            }

            var turn = DiveHudText.RoundSpeed(motion.Turn);
            if (turn != shownTurn)
            {
                shownTurn = turn;
                pilotTurn.text = DiveHudText.Turn(turn);
            }

            var vertical = DiveHudText.RoundSpeed(motion.Vertical * 10f);
            if (vertical != shownVertical)
            {
                shownVertical = vertical;
                pilotVertical.text = DiveHudText.Vertical(vertical);
            }
        }

        void ShowEngine()
        {
            var vessel = crew.Vessel;
            var engine = (vessel.SpeedLevel, vessel.UnitsOf(EnergySystem.Movement), vessel.DemandOf(EnergySystem.Movement),
                crew.EnergyPanel.ChangeOf(EnergySystem.Movement));
            if (engine != shownEngine)
            {
                shownEngine = engine;
                var (level, units, demand, change) = engine;
                pilotEngine.text = EnergyText.Pilot(level, units, demand, vessel.MaxSpeed * KmhPerMetersPerSecond, change);
                pilotEngine.EnableInClassList(ChangedClass, change != 0);
            }
        }

        void ShowNotice(DiveNotice notice)
        {
            // Lo cuenta portalScreen, en ExpeditionHud.
            if (notice == DiveNotice.PortalCrossed)
            {
                return;
            }

            diveNotice.text = DiveHudText.Notice(notice);
            SetVisible(diveNotice, true);
            noticeHide.ExecuteLater(NoticeMs);
        }

        static void SetVisible(VisualElement element, bool isVisible)
        {
            element.EnableInClassList(HiddenClass, !isVisible);
        }
    }
}
