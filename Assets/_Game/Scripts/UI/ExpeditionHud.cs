using System.Collections.Generic;
using Submarine.Loot;
using Submarine.Piloting;
using Submarine.Player;
using Submarine.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Submarine.UI
{
    /// <summary>
    /// Oxígeno, efectos de la comida, mira del arpón, presión, inventario, barra de recogida, mensajes, plazos de los cuerpos, avisos comunes, muerte, destrucción, cruces y espera del jugador de este equipo.
    /// Sin reglas propias.
    /// </summary>
    // Después de Crew, que elige a quién se mira.
    [DefaultExecutionOrder(10)]
    public sealed class ExpeditionHud : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const string EmptyClass = "secondary-text";
        const string LowClass = "warning--low";
        const string CriticalClass = "warning--critical";
        const string RescueLineClass = "rescue-line";
        const string RescueNameClass = "rescue-name";
        const string RescueStatusClass = "rescue-status";
        const long RefreshMs = 100;

        // Segundos en pantalla.
        const float LowWarningTime = 5f;
        const float NoticeTime = 3f;
        const float CargoDroppedTime = 5f;
        const float HitFlashTime = 0.3f;

        // Desde aquí se resalta un plazo.
        const int LastRescueSeconds = 60;

        const int MaxCrewNotices = 4;

        // En un asiento, con el cuarto la columna pisaría los avisos de abajo.
        const int MaxSeatedCrewNotices = 3;
        const long CrewNoticeMs = 5000;

        // Partes de la destrucción: entre las dos se va a negro. Después, su texto.
        const float BlackoutStart = 0.25f;
        const float BlackoutEnd = 0.75f;

        // Segundos en negro al cruzar la puerta de una base, y los que tarda en aclararse.
        const float BaseBlackTime = 0.1f;
        const float BaseFadeTime = 0.4f;

        // Segundos. Lo más que avanza el fundido de un cruce en un fotograma: tras uno largo, el de cargar la fosa, la imagen no vuelve de golpe.
        const float MaxCrossingStep = 0.1f;

        // Tono de aviso.
        const int SampleRate = 44100;
        const float BeepTime = 0.15f;
        const float BeepVolume = 0.3f;

        // Dos toques secos y graves.
        const float RejectedBeepTime = 0.07f;
        const float RejectedBeepGap = 0.05f;

        // Ningún valor real: obliga a escribir el primer texto.
        const int NotShown = int.MinValue;

        [SerializeField] UIDocument document;
        [SerializeField] NetworkManager networkManager;
        [SerializeField] AudioSource warningSound;
        [SerializeField] DiverSettings diver;

        [Header("Avisos de oxígeno")]
        [Tooltip("Segundos de reserva.")]
        [SerializeField, Min(0f)] float lowOxygen = 100f;
        [SerializeField, Min(0f)] float criticalOxygen = 30f;

        readonly Label[] slots = new Label[Inventory.SlotCount];
        VisualElement oxygenPanel, oxygenFill, inventoryPanel, holdBar, holdFill, spectatePanel, deathScreen, portalScreen, layerScreen, baseScreen, rescueList,
            crewNotices, roomScreen, endScreen;
        Label effectSwim, effectGuard, oxygenText, oxygenWarning, pressureWarning, inventoryBody, inventoryTool, inventoryWeight, inventoryKeys, actionNotice, spectateTitle, spectateHint, spectateKeys,
            deathText;
        IVisualElementScheduledItem refresh;
        AudioClip lowBeeps, criticalBeeps, rejectedBeeps, harpoonReady;
        HarpoonReticle harpoon;

        NetworkObject player;
        PlayerAvatar avatar;
        PlayerInteraction interaction;
        Crew crew;
        CrewNotices notices;

        float lowWarningEnd, limitWarningEnd, noticeEnd, portalScreenEnd, hitFlashEnd;

        // Dónde estaba en el fotograma anterior aquel por quien se mira, y cuándo hizo falta el último fundido de las bases.
        Vector3 watchedPosition;
        float baseCrossTime;

        // De 0 a 1. Lo tapada que está la imagen en un cruce entre fosas.
        float crossingShade;

        // De 0 a 1. Lo negra que está la pantalla en una destrucción.
        float blackout;

        // Lo que hay escrito, para no crear otro texto si no cambia.
        OxygenLevel shownLevel;
        int shownPercent, shownWarningSeconds;

        // Segundos de cada efecto. 0 si no está activo.
        int shownSwim, shownGuard;

        // Segundos para el golpe de la presión, o NotShown.
        int shownPressure;
        Inventory shownItems;
        int shownSlots;
        ushort shownBody;
        Tool? shownTool;
        (int weight, int max) shownWeight;
        (PlayerAvatar observed, LifeState life, bool isDiveActive, int secondsLeft, BodyEntry body, int rescueSeconds)
            shownSpectate;

        // Una por línea de rescueList.
        readonly List<(ushort body, int seconds)> shownRescues = new List<(ushort body, int seconds)>();

        /// <summary>La partida en la que está el jugador, o null sin avatar.</summary>
        public MatchController Match => crew == null ? null : crew.Match;

        void OnEnable()
        {
            FindElements(document.rootVisualElement);
            lowBeeps = CreateBeeps("Oxígeno bajo", 2, 660f, BeepTime, BeepTime);
            criticalBeeps = CreateBeeps("Oxígeno crítico", 5, 990f, BeepTime, BeepTime);

            // 360 Hz a la mitad, para altavoces pequeños.
            rejectedBeeps = CreateBeeps("Cambio de energía rechazado", 2, 180f, RejectedBeepTime, RejectedBeepGap, 0.5f);
            harpoonReady = ProvisionalSounds.CreateHarpoonReady();
            shownItems = default;
            shownSlots = NotShown;
            shownPressure = NotShown;
            shownSwim = shownGuard = 0;
            shownBody = 0;
            shownTool = null;
            shownWeight = (NotShown, NotShown);
            ClearRescues();
            shownSpectate = default;
            HideAll();
            refresh = oxygenPanel.schedule.Execute(Refresh).Every(RefreshMs);
        }

        void OnDisable()
        {
            refresh.Pause();
            SetPlayer(null);
            Destroy(lowBeeps);
            Destroy(criticalBeeps);
            Destroy(rejectedBeeps);
            Destroy(harpoonReady);
        }

        void FindElements(VisualElement root)
        {
            oxygenPanel = root.Q("oxygenPanel");
            effectSwim = root.Q<Label>("effectSwim");
            effectGuard = root.Q<Label>("effectGuard");
            oxygenText = root.Q<Label>("oxygenText");
            oxygenFill = root.Q("oxygenFill");
            oxygenWarning = root.Q<Label>("oxygenWarning");
            pressureWarning = root.Q<Label>("pressureWarning");
            inventoryPanel = root.Q("inventoryPanel");
            inventoryBody = root.Q<Label>("inventoryBody");
            inventoryTool = root.Q<Label>("inventoryTool");
            inventoryWeight = root.Q<Label>("inventoryWeight");
            inventoryKeys = root.Q<Label>("inventoryKeys");
            for (var i = 0; i < slots.Length; i++)
            {
                slots[i] = root.Q<Label>($"inventorySlot{i + 1}");
            }

            actionNotice = root.Q<Label>("actionNotice");
            harpoon = new HarpoonReticle(root.Q("harpoonReticle"), root.Q("harpoonRing"));
            holdBar = root.Q("holdBar");
            holdFill = root.Q("holdFill");
            spectatePanel = root.Q("spectatePanel");
            spectateTitle = root.Q<Label>("spectateTitle");
            spectateHint = root.Q<Label>("spectateHint");
            spectateKeys = root.Q<Label>("spectateKeys");
            deathScreen = root.Q("deathScreen");
            deathText = root.Q<Label>("deathText");
            portalScreen = root.Q("portalScreen");
            layerScreen = root.Q("layerScreen");
            baseScreen = root.Q("baseScreen");
            rescueList = root.Q("rescueList");
            crewNotices = root.Q("crewNotices");
            roomScreen = root.Q("roomScreen");
            endScreen = root.Q("endScreen");
        }

        // Cada fotograma: la barra dura medio segundo, el aro del arpón se rellena y el negro tapa el cambio de cámara. Lo demás va en Refresh.
        void Update()
        {
            // Aquí y no en Refresh: quien entra a mitad de un cruce lo ve negro desde el primero.
            var current = networkManager.IsConnectedClient ? networkManager.LocalClient.PlayerObject : null;
            if (current != player)
            {
                SetPlayer(current);
            }

            if (player == null)
            {
                return;
            }

            if (crew.Match.Info.Phase == MatchPhase.Ended)
            {
                if (IsShowingDestruction)
                {
                    ShowDestruction();
                }

                return;
            }

            SetVisible(deathScreen, avatar.Vitals.IsDying);
            if (avatar.Vitals.IsDying)
            {
                deathText.text = ExpeditionHudText.Death(avatar.Vitals.WasKilledByShark);
            }

            // La de una avería se ve también a cero, y aunque repare otro. El baúl no usa barra: no tiene progreso.
            var site = crew.Repairs.Aimed;
            var isFaultAimed = site != Repairs.NoSite;
            var progress = isFaultAimed ? crew.Hull.FaultAt(site).Progress : interaction.HoldProgress;
            var isShown = isFaultAimed || progress > 0f;
            SetVisible(holdBar, isShown);
            if (isShown)
            {
                holdFill.style.width = Length.Percent(progress * 100f);
            }

            ShowHarpoon();
        }

        void ShowHarpoon()
        {
            if (!avatar.IsAlive || IsPaused || IsCrossing || !Water.IsInOpenWater(avatar.transform.position))
            {
                harpoon.Hide();
            }
            else if (harpoon.Show(avatar.Suit.HarpoonCharge))
            {
                warningSound.PlayOneShot(harpoonReady);
            }
        }

        // Después de cualquier traslado de este fotograma: el negro tapa ya la primera imagen del otro lado.
        void LateUpdate()
        {
            if (player == null)
            {
                return;
            }

            var watched = avatar.IsAlive ? avatar : crew.Observed;
            if (watched != null)
            {
                var position = watched.transform.position;
                if (NeedsBaseFade(watchedPosition, position))
                {
                    baseCrossTime = Time.unscaledTime;
                }

                watchedPosition = position;
            }

            var opacity = 1f - Mathf.InverseLerp(BaseBlackTime, BaseBlackTime + BaseFadeTime, Time.unscaledTime - baseCrossTime);
            SetVisible(baseScreen, opacity > 0f);
            if (opacity > 0f)
            {
                baseScreen.style.opacity = opacity;
            }

            if (crew.Match.Info.Phase != MatchPhase.Ended)
            {
                ShowCrossing();
            }
        }

        // Entero en el fotograma en que se cambia de fosa. El violeta del portal de la primera, donde no se carga nada, sale y se va de golpe.
        void ShowCrossing()
        {
            var crossing = crew.Dive.Crossing;
            crossingShade = CrossingShade(crossingShade, crossing.Phase,
                Mathf.Min(Time.unscaledDeltaTime, MaxCrossingStep) / crew.Dive.FadeTime);
            var isInstant = Time.unscaledTime < portalScreenEnd;
            SetVisible(portalScreen, isInstant || (crossing.IsPortal && crossingShade > 0f));
            portalScreen.style.opacity = isInstant ? 1f : crossingShade;
            SetVisible(layerScreen, !crossing.IsPortal && crossingShade > 0f);
            layerScreen.style.opacity = crossingShade;
        }

        /// <summary>De 0 a 1, lo tapada que queda la imagen después de este fotograma.</summary>
        /// <param name="step">Lo que cambia en él.</param>
        public static float CrossingShade(float shade, CrossingPhase phase, float step)
        {
            return phase switch
            {
                CrossingPhase.Leaving => Mathf.Min(1f, shade + step),
                CrossingPhase.Arriving => 1f,
                _ => Mathf.Max(0f, shade - step)
            };
        }

        /// <summary>Entre un fotograma y el siguiente se cruza la puerta de una base.</summary>
        public static bool NeedsBaseFade(Vector3 from, Vector3 to) => WorldInteriors.IsInside(from) != WorldInteriors.IsInside(to);

        void Refresh()
        {
            // Un avatar destruido cuenta como ninguno.
            if (player == null)
            {
                HideAll();
                return;
            }

            if (crew.Match.Info.Phase == MatchPhase.Ended)
            {
                HideEnded();
                return;
            }

            // La partida nueva puede llegar a un cliente antes de que saque endScreen.
            if (blackout > 0f)
            {
                ResetDeathScreen();
            }

            ShowPressure();
            if (avatar.IsAlive)
            {
                ShowOxygen(avatar.Vitals.Oxygen);
                ShowEffects();
                ShowInventory(avatar.Inventory.Items);
                ShowBodyWeight();
                ShowTool();
                ShowRescues();
                SetVisible(spectatePanel, false);
            }
            else
            {
                HideAlive();
                ShowSpectate();
            }

            TrimCrewNotices(MaxVisibleCrewNotices);

            // Al cerrar la pausa no vuelve un mensaje viejo.
            if (IsPaused)
            {
                noticeEnd = 0f;
            }

            SetVisible(actionNotice, Time.unscaledTime < noticeEnd);
        }

        bool IsPaused => !roomScreen.ClassListContains(HiddenClass);

        void SetPlayer(NetworkObject newPlayer)
        {
            // Aunque el avatar ya se haya destruido, la suscripción se quita igual.
            if (interaction is not null)
            {
                interaction.ActionNoticeRaised -= ShowNotice;
                avatar.Inventory.CargoDropped -= ShowCargoDropped;
                avatar.Vitals.Struck -= FlashOxygen;
                notices.Received -= ShowCrewNotice;
                crew.Dive.NoticeReceived -= OnDiveNotice;
                crew.EnergyPanel.Rejected -= ShowEnergyRejected;
                crew.Repairs.TimedOut -= ShowToolTimedOut;
                crew.Hull.LimitNeared -= OnLimitNeared;
            }

            player = newPlayer;
            avatar = null;
            interaction = null;
            crew = null;
            notices = null;
            shownBody = 0;
            ClearRescues();
            HideAll();
            crewNotices.Clear();
            if (player != null)
            {
                avatar = player.GetComponent<PlayerAvatar>();
                interaction = player.GetComponent<PlayerInteraction>();
                crew = avatar.Crew;

                // Quien vuelve a la partida dentro de una base no ha cruzado nada.
                watchedPosition = avatar.transform.position;
                baseCrossTime = float.NegativeInfinity;

                // Quien entra a mitad de un cruce tampoco lo ve.
                crossingShade = crew.Dive.IsCrossing ? 1f : 0f;
                notices = crew.Notices;
                interaction.ActionNoticeRaised += ShowNotice;
                avatar.Inventory.CargoDropped += ShowCargoDropped;
                avatar.Vitals.Struck += FlashOxygen;
                notices.Received += ShowCrewNotice;
                crew.Dive.NoticeReceived += OnDiveNotice;
                crew.EnergyPanel.Rejected += ShowEnergyRejected;
                crew.Repairs.TimedOut += ShowToolTimedOut;
                crew.Hull.LimitNeared += OnLimitNeared;
            }
        }

        void HideAll()
        {
            HideHud();
            ResetDeathScreen();
        }

        void HideEnded()
        {
            HideHud();
            if (crew.Match.Info.IsDestroyed)
            {
                crewNotices.Clear();
            }

            if (!IsShowingDestruction)
            {
                ResetDeathScreen();
            }
        }

        // Todo menos deathScreen, que tapa la destrucción.
        void HideHud()
        {
            HideAlive();
            SetVisible(pressureWarning, false);
            limitWarningEnd = 0f;
            SetVisible(spectatePanel, false);
            SetVisible(portalScreen, false);
            SetVisible(layerScreen, false);
            SetVisible(baseScreen, false);
            portalScreenEnd = crossingShade = 0f;
        }

        // Oculta y como se ve al morir.
        void ResetDeathScreen()
        {
            SetVisible(deathScreen, false);
            deathScreen.style.opacity = StyleKeyword.Null;
            blackout = 0f;
        }

        // Lo que solo ve un vivo. Al volver se escribe todo de nuevo.
        void HideAlive()
        {
            SetVisible(oxygenPanel, false);
            SetVisible(oxygenWarning, false);
            SetVisible(inventoryPanel, false);
            SetVisible(rescueList, false);
            SetVisible(holdBar, false);
            SetVisible(actionNotice, false);
            harpoon.Hide();
            warningSound.Stop();
            SetLevel(OxygenLevel.Normal);
            shownPercent = NotShown;
            lowWarningEnd = noticeEnd = hitFlashEnd = 0f;
        }

        // Oxígeno

        void ShowOxygen(float seconds)
        {
            var level = ExpeditionHudText.Level(seconds, lowOxygen, criticalOxygen);
            var isWorse = level > shownLevel;
            var percent = ExpeditionHudText.RoundUp(seconds / avatar.Suit.OxygenTime * 100f);
            if (level != shownLevel || percent != shownPercent)
            {
                SetLevel(level);
                shownPercent = percent;
                oxygenText.text = ExpeditionHudText.Oxygen(level, percent);
                oxygenFill.style.width = Length.Percent(percent);
            }

            // Después de SetLevel, que deja el del nivel.
            oxygenPanel.EnableInClassList(CriticalClass, level == OxygenLevel.Critical || Time.unscaledTime < hitFlashEnd);
            SetVisible(oxygenPanel, true);
            if (isWorse)
            {
                StartWarning(level, seconds);
            }

            if (level == OxygenLevel.Critical)
            {
                WriteWarning(level, ExpeditionHudText.RoundUp(seconds));
            }

            var isLowWarning = level == OxygenLevel.Low && Time.unscaledTime < lowWarningEnd;
            SetVisible(oxygenWarning, isLowWarning || level == OxygenLevel.Critical);
        }

        // Encima del oxígeno, en su mismo panel.
        void ShowEffects()
        {
            var swim = KitchenText.Seconds(avatar.Effects.SecondsLeft(ItemEffect.Swim));
            if (swim != shownSwim)
            {
                shownSwim = swim;
                effectSwim.text = KitchenText.SwimEffect(swim, diver);
                SetVisible(effectSwim, swim > 0);
            }

            var guard = KitchenText.Seconds(avatar.Effects.SecondsLeft(ItemEffect.Resistance));
            if (guard != shownGuard)
            {
                shownGuard = guard;
                effectGuard.text = KitchenText.ResistanceEffect(guard);
                SetVisible(effectGuard, guard > 0);
            }
        }

        // Presión

        void OnLimitNeared()
        {
            limitWarningEnd = Time.unscaledTime + LowWarningTime;
            shownPressure = NotShown;
            pressureWarning.text = ExpeditionHudText.LimitNear(crew.Vessel.MaxDepth);
        }

        // Solo a bordo, también para quien mira por otro.
        void ShowPressure()
        {
            var isPressed = crew.Hull.PressureSecondsLeft is float;
            if (crew.Hull.PressureSecondsLeft is float left && ExpeditionHudText.RoundUp(left) != shownPressure)
            {
                shownPressure = ExpeditionHudText.RoundUp(left);
                pressureWarning.text = ExpeditionHudText.Pressure(shownPressure);
                limitWarningEnd = 0f;
            }

            pressureWarning.EnableInClassList(LowClass, !isPressed);
            pressureWarning.EnableInClassList(CriticalClass, isPressed);
            SetVisible(pressureWarning, crew.IsViewAboard && (isPressed || Time.unscaledTime < limitWarningEnd));
        }

        // Lo quita ShowOxygen.
        void FlashOxygen()
        {
            hitFlashEnd = Time.unscaledTime + HitFlashTime;
            oxygenPanel.AddToClassList(CriticalClass);
        }

        void SetLevel(OxygenLevel level)
        {
            // Al reponer, el aviso de la bajada anterior ya no cuenta.
            if (level < shownLevel)
            {
                lowWarningEnd = 0f;
                warningSound.Stop();
            }

            shownLevel = level;
            oxygenPanel.EnableInClassList(LowClass, level == OxygenLevel.Low);
            oxygenPanel.EnableInClassList(CriticalClass, level == OxygenLevel.Critical);
            oxygenWarning.EnableInClassList(LowClass, level == OxygenLevel.Low);
            oxygenWarning.EnableInClassList(CriticalClass, level == OxygenLevel.Critical);
        }

        void StartWarning(OxygenLevel level, float seconds)
        {
            lowWarningEnd = Time.unscaledTime + LowWarningTime;
            shownWarningSeconds = NotShown;
            WriteWarning(level, ExpeditionHudText.RoundUp(seconds));
            warningSound.clip = level == OxygenLevel.Critical ? criticalBeeps : lowBeeps;
            warningSound.Play();
        }

        void WriteWarning(OxygenLevel level, int seconds)
        {
            if (seconds != shownWarningSeconds)
            {
                shownWarningSeconds = seconds;
                oxygenWarning.text = ExpeditionHudText.OxygenWarning(level, seconds);
            }
        }

        /// <param name="gapTime">Segundos de silencio después de cada pitido.</param>
        /// <param name="overtone">De 0 a 1. Volumen de la octava superior.</param>
        static AudioClip CreateBeeps(string clipName, int count, float frequency, float beepTime, float gapTime,
            float overtone = 0f)
        {
            var beepSamples = (int)(SampleRate * beepTime);
            var stepSamples = beepSamples + (int)(SampleRate * gapTime);
            var samples = new float[stepSamples * count];
            for (var i = 0; i < samples.Length; i++)
            {
                var position = i % stepSamples;
                if (position < beepSamples)
                {
                    // Sube y baja de volumen para que no chasquee.
                    var envelope = Mathf.Sin(Mathf.PI * position / beepSamples);
                    var angle = 2f * Mathf.PI * frequency * position / SampleRate;
                    samples[i] = BeepVolume * envelope * (Mathf.Sin(angle) + overtone * Mathf.Sin(2f * angle));
                }
            }

            var clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // Inventario

        void ShowInventory(Inventory items)
        {
            var settings = avatar.Inventory.Settings;

            // El primer texto del UXML ya es el de un inventario vacío.
            if (!items.Equals(shownItems))
            {
                shownItems = items;
                for (var i = 0; i < slots.Length; i++)
                {
                    var stack = items[i];
                    var item = stack.IsEmpty
                        ? string.Empty
                        : ExpeditionHudText.Item(settings.Items[stack.Item].Name, stack.Count);
                    slots[i].text = ExpeditionHudText.Slot(i + 1, item);
                    slots[i].EnableInClassList(EmptyClass, stack.IsEmpty);
                }
            }

            var count = avatar.Inventory.Slots;
            if (count != shownSlots)
            {
                shownSlots = count;
                inventoryKeys.text = ExpeditionHudText.SlotKeys(count);
                for (var i = 0; i < slots.Length; i++)
                {
                    SetVisible(slots[i], i < count);
                }
            }

            SetVisible(inventoryPanel, true);
        }

        // Aparte de los objetos: cambia también al coger y dejar un cuerpo.
        void ShowBodyWeight()
        {
            var inventory = avatar.Inventory;
            var isCarrying = crew.Bodies.TryFindCarried(avatar.OwnerClientId, out var body);
            if (isCarrying && body.Id != shownBody)
            {
                shownBody = body.Id;
                inventoryBody.text = ExpeditionHudText.BodyWeight(body.Name.ToString(), inventory.BodyWeight);
            }

            SetVisible(inventoryBody, isCarrying);
            var weight = (inventory.TotalWeight, inventory.MaxWeight);
            if (weight != shownWeight)
            {
                shownWeight = weight;
                inventoryWeight.text = ExpeditionHudText.Weight(inventory.TotalWeight, inventory.MaxWeight);
            }
        }

        void ShowTool()
        {
            var isHolding = crew.Repairs.TryFindHeld(avatar.OwnerClientId, out var tool);
            if (isHolding && tool != shownTool)
            {
                shownTool = tool;
                inventoryTool.text = RepairText.InHand(tool);
            }

            SetVisible(inventoryTool, isHolding);
        }

        // Plazos

        // Quien muere sin inmersión en curso no tiene plazo.
        void ShowRescues()
        {
            var bodies = crew.Bodies;
            var count = crew.Dive.IsDiveActive && !IsCrossing ? bodies.Count : 0;
            while (rescueList.childCount > count)
            {
                rescueList.RemoveAt(rescueList.childCount - 1);
                shownRescues.RemoveAt(shownRescues.Count - 1);
            }

            while (rescueList.childCount < count)
            {
                rescueList.Add(CreateRescueLine());
                shownRescues.Add(default);
            }

            for (var i = 0; i < count; i++)
            {
                ShowRescue(i, bodies[i]);
            }

            SetVisible(rescueList, count > 0);
        }

        // El nombre y su tiempo, aparte: así se recorta solo el nombre.
        static VisualElement CreateRescueLine()
        {
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.AddToClassList(RescueLineClass);
            foreach (var textClass in new[] { RescueNameClass, RescueStatusClass })
            {
                var label = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
                label.AddToClassList(textClass);
                line.Add(label);
            }

            return line;
        }

        // El reloj de un cliente va un poco por detrás: sin el tope empezaría en 10:01.
        int RescueSeconds(BodyEntry body)
        {
            return ExpeditionHudText.RoundUp(Mathf.Min(crew.Bodies.SecondsLeft(body), diver.BodyTime));
        }

        void ShowRescue(int line, BodyEntry body)
        {
            var seconds = body.IsRescued ? NotShown : RescueSeconds(body);
            if (shownRescues[line] == (body.Id, seconds))
            {
                return;
            }

            shownRescues[line] = (body.Id, seconds);
            var row = rescueList[line];
            var rescueName = (Label)row[0];
            var status = (Label)row[1];
            rescueName.text = ExpeditionHudText.RescueName(body.Name.ToString(), body.IsRescued);
            status.text = body.IsRescued ? ExpeditionHudText.Aboard : ExpeditionHudText.RescueTime(seconds);
            rescueName.EnableInClassList(EmptyClass, body.IsRescued);
            status.EnableInClassList(EmptyClass, body.IsRescued);
            row.EnableInClassList(LowClass, !body.IsRescued && seconds <= LastRescueSeconds);
        }

        void ClearRescues()
        {
            rescueList.Clear();
            shownRescues.Clear();
        }

        // Mensajes

        void ShowNotice(ActionNotice notice)
        {
            var inventory = avatar.Inventory;
            var treasureCogs = inventory.Settings.Items[LootSettings.Treasure].Cogs;
            ShowActionNotice(ExpeditionHudText.Notice(notice, inventory.TotalWeight, inventory.MaxWeight, treasureCogs));
        }

        void ShowCargoDropped(Inventory dropped)
        {
            ShowActionNotice(ExpeditionHudText.CargoDropped(dropped), CargoDroppedTime);
        }

        // Solo llega a quien hizo clic.
        void ShowEnergyRejected(EnergySystem system, EnergyResult result)
        {
            var systemName = crew.Vessel.Settings.EnergySystems[(int)system].Name;
            ShowActionNotice(EnergyText.Rejected(system, systemName, result));
            warningSound.PlayOneShot(rejectedBeeps);
        }

        // Solo llega a quien la llevaba.
        void ShowToolTimedOut(Tool tool) => ShowActionNotice(RepairText.ToolTimedOut(tool));

        /// <summary>Mensaje breve para quien actúa. Sustituye al anterior.</summary>
        /// <param name="time">Segundos en pantalla.</param>
        public void ShowActionNotice(string text, float time = NoticeTime)
        {
            actionNotice.text = text;
            noticeEnd = Time.unscaledTime + time;
            SetVisible(actionNotice, true);
        }

        // Avisos comunes

        // Llegan pocos por partida: no compensa reutilizar las etiquetas.
        void ShowCrewNotice(CrewNotice notice)
        {
            // Quien nada no se entera de las averías, ni después al entrar.
            if (crew.Match.Info.IsDestroyed || (notice.Kind == CrewNoticeKind.Fault && !crew.IsViewAboard))
            {
                return;
            }

            TrimCrewNotices(MaxVisibleCrewNotices - 1);
            var label = new Label(StoreText.Notice(notice)) { enableRichText = false, pickingMode = PickingMode.Ignore };
            label.AddToClassList("hud-box");
            label.EnableInClassList(LowClass, notice.Kind == CrewNoticeKind.SaveFailed || notice.Kind == CrewNoticeKind.Fault
                || notice.Kind == CrewNoticeKind.Pressure);
            crewNotices.Add(label);
            label.schedule.Execute(label.RemoveFromHierarchy).ExecuteLater(CrewNoticeMs);
        }

        int MaxVisibleCrewNotices => crew.Vessel.FindSeat(avatar.OwnerClientId) == null ? MaxCrewNotices : MaxSeatedCrewNotices;

        // Quita los más antiguos.
        void TrimCrewNotices(int max)
        {
            while (crewNotices.childCount > max)
            {
                crewNotices.RemoveAt(0);
            }
        }

        // Cruce de un portal o de una brecha

        bool IsCrossing => Time.unscaledTime < portalScreenEnd || crossingShade > 0f;

        void OnDiveNotice(DiveNotice notice)
        {
            if (notice == DiveNotice.PortalCrossed)
            {
                portalScreenEnd = Time.unscaledTime + diver.CrossTime;

                // Los plazos se leen por encima del violeta: se quitan ya, sin esperar a Refresh.
                ShowRescues();
            }
        }

        // Destrucción

        // Hasta que endScreen la tapa: si no, entre medias se vería la escena.
        bool IsShowingDestruction => crew.Match.Info.IsDestroyed && endScreen.ClassListContains(HiddenClass);

        void ShowDestruction()
        {
            // Quien acababa de morir ya estaba en negro, y sigue. Nunca se aclara.
            var progress = crew.Match.DestructionProgress;
            var fade = avatar.Vitals.IsDying ? 1f : Mathf.InverseLerp(BlackoutStart, BlackoutEnd, progress);
            blackout = Mathf.Max(blackout, fade);
            deathScreen.style.opacity = blackout;
            deathText.text = progress < BlackoutEnd ? string.Empty : ExpeditionHudText.VesselDestroyed;
            SetVisible(deathScreen, true);
        }

        // Muerte y espera

        void ShowSpectate()
        {
            var info = crew.Match.Info;
            var isAwaiting = info.Phase == MatchPhase.Waiting;
            var observed = crew.Observed;

            // El reloj de un cliente va un poco por detrás: sin el tope empezaría en 61.
            var secondsLeft = isAwaiting
                ? ExpeditionHudText.RoundUp(Mathf.Min(crew.Match.SecondsLeft, diver.AbsenceTime))
                : NotShown;
            var isDiveActive = crew.Dive.IsDiveActive;
            var hasBody = crew.Bodies.TryFindOwned(avatar.OwnerClientId, out var body) && isDiveActive;
            var rescueSeconds = hasBody && !body.IsRescued ? RescueSeconds(body) : NotShown;
            var spectate = (observed, avatar.Vitals.Life, isDiveActive, secondsLeft, body, rescueSeconds);
            if (!spectate.Equals(shownSpectate))
            {
                shownSpectate = spectate;
                if (isAwaiting)
                {
                    var names = info.Names.ToString();
                    spectateTitle.text = ExpeditionHudText.Awaiting(names, secondsLeft);
                    spectateHint.text = ExpeditionHudText.AwaitingHint(names);
                }
                else if (observed != null)
                {
                    spectateTitle.text = ExpeditionHudText.Watching(observed.PlayerName);
                    spectateHint.text = hasBody
                        ? WriteRescueHint(body, rescueSeconds)
                        : ExpeditionHudText.WatchingHint(avatar.Vitals.Life, isDiveActive);
                }

                var isLastMinute = !isAwaiting && rescueSeconds != NotShown && rescueSeconds <= LastRescueSeconds;
                spectatePanel.EnableInClassList(LowClass, isLastMinute);
            }

            SetVisible(spectateKeys, !isAwaiting && crew.CountAlive() > 1);
            SetVisible(spectatePanel, !avatar.Vitals.IsDying && (isAwaiting || observed != null));
        }

        string WriteRescueHint(BodyEntry body, int seconds)
        {
            if (body.IsRescued)
            {
                return ExpeditionHudText.RescuedHint;
            }

            // Quien acaba de entrar puede recibir el cuerpo antes que a su portador.
            var carrier = body.IsCarried ? crew.FindAvatar(body.CarrierId) : null;
            return ExpeditionHudText.RescueHint(carrier == null ? string.Empty : carrier.PlayerName, seconds);
        }

        static void SetVisible(VisualElement element, bool isVisible)
        {
            element.EnableInClassList(HiddenClass, !isVisible);
        }
    }
}
