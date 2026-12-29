using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Submarine.Online;
using Submarine.Player;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Submarine.UI
{
    /// <summary>Conecta las pantallas de MainMenu.uxml con <see cref="SessionService"/>. Flujo en Docs/UI.md.</summary>
    public sealed class MainMenuScreen : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const string PrimaryClass = "button--primary";
        const string InRoomClass = "root--room";
        const long RoomRefreshMs = 500;
        const long MatchRefreshMs = 100;
        const long CopiedMessageMs = 2000;

        [SerializeField] UIDocument document;
        [SerializeField] SessionService service;
        [SerializeField] ExpeditionHud expedition;
        [SerializeField] SurfaceRoom surfaceRoom;
        [SerializeField] StorePanel store;
        [SerializeField] SuitPanel suits;
        [SerializeField] KitchenPanel kitchen;

        VisualElement background, menuScreen, confirmScreen, joinScreen, connectingScreen, errorScreen, roomScreen, storeScreen, suitScreen, kitchenScreen, endScreen;
        VisualElement currentScreen, originScreen;
        TextField nameField, codeField;
        Label nameHint, saveInfo, listStatus, connectingText, errorText, roomName, roomCode, playerCount, hudCode, hudPlayers;
        Label endReason, endLastDeath, endWheels, endWaiting;
        Button continueButton, confirmBackButton;
        Button createButton, joinButton, enterButton, cancelButton, retryButton, errorBackButton, copyButton, resumeButton, leaveButton, newGameButton, endLeaveButton;
        ScrollView sessionList;
        IVisualElementScheduledItem roomRefresh, matchRefresh, copyTextReset;

        CancellationTokenSource lifetime;
        CancellationTokenSource connection;
        CancellationTokenSource listRequest;
        Action lastAttempt;
        OnlineError? roomEndedError;

        // Con la que seguiría continueButton. Null si no hay o no se puede leer.
        SaveData savedGame;

        void OnEnable()
        {
            lifetime = new CancellationTokenSource();
            FindElements(document.rootVisualElement);
            ConnectElements(document.rootVisualElement);
            service.Ended += OnRoomEnded;
            store.Toggled += OnStoreToggled;
            suits.Toggled += OnSuitsToggled;
            kitchen.Toggled += OnKitchenToggled;

            ValidateCode();
            ShowMenu();
        }

        void OnDisable()
        {
            service.Ended -= OnRoomEnded;
            store.Toggled -= OnStoreToggled;
            suits.Toggled -= OnSuitsToggled;
            kitchen.Toggled -= OnKitchenToggled;
            lifetime.Cancel();
            lifetime.Dispose();
            connection = null;
            listRequest = null;
        }

        void FindElements(VisualElement root)
        {
            background = root.Q("root");
            hudCode = root.Q<Label>("hudCode");
            hudPlayers = root.Q<Label>("hudPlayers");

            menuScreen = root.Q("menuScreen");
            nameField = root.Q<TextField>("nameField");
            nameHint = root.Q<Label>("nameHint");
            saveInfo = root.Q<Label>("saveInfo");
            continueButton = root.Q<Button>("continueButton");
            createButton = root.Q<Button>("createButton");
            joinButton = root.Q<Button>("joinButton");

            confirmScreen = root.Q("confirmScreen");
            confirmBackButton = root.Q<Button>("confirmBackButton");

            joinScreen = root.Q("joinScreen");
            codeField = root.Q<TextField>("codeField");
            enterButton = root.Q<Button>("enterButton");
            listStatus = root.Q<Label>("listStatus");
            sessionList = root.Q<ScrollView>("sessionList");

            connectingScreen = root.Q("connectingScreen");
            connectingText = root.Q<Label>("connectingText");
            cancelButton = root.Q<Button>("cancelButton");

            errorScreen = root.Q("errorScreen");
            errorText = root.Q<Label>("errorText");
            retryButton = root.Q<Button>("retryButton");
            errorBackButton = root.Q<Button>("errorBackButton");

            roomScreen = root.Q("roomScreen");
            roomName = root.Q<Label>("roomName");
            roomCode = root.Q<Label>("roomCode");
            playerCount = root.Q<Label>("playerCount");
            copyButton = root.Q<Button>("copyButton");
            resumeButton = root.Q<Button>("resumeButton");
            leaveButton = root.Q<Button>("leaveButton");

            storeScreen = root.Q("storeScreen");
            suitScreen = root.Q("suitScreen");
            kitchenScreen = root.Q("kitchenScreen");

            endScreen = root.Q("endScreen");
            endReason = root.Q<Label>("endReason");
            endLastDeath = root.Q<Label>("endLastDeath");
            endWheels = root.Q<Label>("endWheels");
            endWaiting = root.Q<Label>("endWaiting");
            newGameButton = root.Q<Button>("newGameButton");
            endLeaveButton = root.Q<Button>("endLeaveButton");
        }

        void ConnectElements(VisualElement root)
        {
            nameField.RegisterValueChangedCallback(_ => ValidateName());
            continueButton.clicked += ContinueGame;
            createButton.clicked += AskToCreate;
            root.Q<Button>("confirmCreateButton").clicked += CreateGame;
            confirmBackButton.clicked += ShowMenu;
            joinButton.clicked += ShowJoin;
            root.Q<Button>("quitButton").clicked += Quit;

            codeField.RegisterValueChangedCallback(_ => ValidateCode());
            codeField.RegisterCallback<KeyDownEvent>(OnCodeKeyDown, TrickleDown.TrickleDown);
            enterButton.clicked += JoinByCode;
            root.Q<Button>("refreshButton").clicked += () => LoadListAsync().Forget();
            root.Q<Button>("joinBackButton").clicked += ShowMenu;

            cancelButton.clicked += CancelConnection;
            retryButton.clicked += () => lastAttempt();
            errorBackButton.clicked += ShowOrigin;

            copyButton.clicked += CopyCode;
            resumeButton.clicked += Play;
            leaveButton.clicked += () => LeaveAsync().Forget();
            endLeaveButton.clicked += () => LeaveAsync().Forget();
            newGameButton.clicked += StartNewGame;
            copyTextReset = copyButton.schedule.Execute(() => copyButton.text = "Copiar código");

            // SessionService no avisa de los cambios de jugadores, código ni estado.
            roomRefresh = roomScreen.schedule.Execute(RefreshRoom).Every(RoomRefreshMs);
            matchRefresh = endScreen.schedule.Execute(RefreshMatch).Every(MatchRefreshMs);

            // Al pulsar en una zona vacía el foco pasa a la raíz, y así Esc sigue funcionando.
            background.focusable = true;
            background.tabIndex = -1;
            background.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            background.RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
        }

        // Pantallas

        /// <param name="screen">Pantalla visible, o null al jugar en la sala sin pausa.</param>
        void Show(VisualElement screen, VisualElement focus)
        {
            currentScreen = screen;
            var isPlaying = screen == null;
            var isInRoom = isPlaying || screen == roomScreen || IsStation(screen) || screen == endScreen;
            background.EnableInClassList(InRoomClass, isInRoom);
            SetPlayerControl(isPlaying);

            menuScreen.EnableInClassList(HiddenClass, screen != menuScreen);
            confirmScreen.EnableInClassList(HiddenClass, screen != confirmScreen);
            joinScreen.EnableInClassList(HiddenClass, screen != joinScreen);
            connectingScreen.EnableInClassList(HiddenClass, screen != connectingScreen);
            errorScreen.EnableInClassList(HiddenClass, screen != errorScreen);
            roomScreen.EnableInClassList(HiddenClass, screen != roomScreen);
            storeScreen.EnableInClassList(HiddenClass, screen != storeScreen);
            suitScreen.EnableInClassList(HiddenClass, screen != suitScreen);
            kitchenScreen.EnableInClassList(HiddenClass, screen != kitchenScreen);
            endScreen.EnableInClassList(HiddenClass, screen != endScreen);

            if (screen != joinScreen)
            {
                CancelList();
            }

            if (isInRoom)
            {
                roomRefresh.Resume();
                matchRefresh.Resume();
            }
            else
            {
                roomRefresh.Pause();
                matchRefresh.Pause();
            }

            // Un elemento recién mostrado no acepta el foco hasta la siguiente actualización.
            focus.schedule.Execute(() => focus.Focus());
        }

        // Las que se abren en la sala y se cierran para volver a ella.
        bool IsStation(VisualElement screen) => screen == storeScreen || screen == suitScreen || screen == kitchenScreen;

        // El avatar lee estas acciones. Desactivadas dan cero y el jugador se queda quieto.
        static void SetPlayerControl(bool isPlaying)
        {
            Cursor.lockState = isPlaying ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !isPlaying;

            var playerActions = InputSystem.actions.FindActionMap("Player");
            if (isPlaying)
            {
                playerActions.Enable();
            }
            else
            {
                playerActions.Disable();
            }
        }

        void ShowMenu()
        {
            ReadSave();
            Show(menuScreen, nameField);
        }

        void ShowJoin()
        {
            Show(joinScreen, codeField);
            LoadListAsync().Forget();
        }

        void ShowOrigin()
        {
            if (originScreen == joinScreen)
            {
                ShowJoin();
            }
            else
            {
                ShowMenu();
            }
        }

        void ShowError(OnlineError error, bool canRetry)
        {
            errorText.text = OnlineErrorText.ToSpanish(error);
            retryButton.EnableInClassList(HiddenClass, !canRetry);
            Show(errorScreen, canRetry ? retryButton : errorBackButton);
        }

        void OnKeyDown(KeyDownEvent keyEvent)
        {
            if (keyEvent.keyCode != KeyCode.Escape)
            {
                return;
            }

            // Evita que el campo de texto deshaga lo escrito.
            keyEvent.StopPropagation();
            // Mantenido, Esc se repite: cerraría la tienda y acto seguido abriría la pausa.
            if (Keyboard.current != null && !Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                return;
            }

            if (currentScreen == joinScreen || currentScreen == confirmScreen)
            {
                ShowMenu();
            }
            else if (currentScreen == errorScreen)
            {
                ShowOrigin();
            }
            else if (currentScreen == connectingScreen)
            {
                CancelConnection();
            }
            else if (currentScreen == null)
            {
                Pause();
            }
            else if (currentScreen == roomScreen && resumeButton.enabledSelf)
            {
                Play();
            }
            else if (currentScreen == storeScreen)
            {
                store.Close();
            }
            else if (currentScreen == suitScreen)
            {
                suits.Close();
            }
            else if (currentScreen == kitchenScreen)
            {
                kitchen.Close();
            }
        }

        // Al jugar, Tab quitaría el foco a la raíz y Esc dejaría de abrir la pausa.
        void OnNavigationMove(NavigationMoveEvent moveEvent)
        {
            if (currentScreen == null)
            {
                moveEvent.StopPropagation();
                background.focusController.IgnoreEvent(moveEvent);
            }
        }

        // Menú y unirse

        // En cada vuelta al menú: jugar la cambia o la borra.
        void ReadSave()
        {
            var exists = surfaceRoom.Save.Exists;
            var canContinue = surfaceRoom.TryReadSave(out var data);
            savedGame = canContinue ? data : null;
            saveInfo.text = canContinue
                ? StoreText.Saved(new DateTime(data.SavedAtUtc, DateTimeKind.Utc).ToLocalTime(), data.Money, data.SpeedLevel)
                : "No se puede leer la partida guardada";

            saveInfo.EnableInClassList(HiddenClass, !exists);
            continueButton.EnableInClassList(HiddenClass, !exists);
            createButton.EnableInClassList(PrimaryClass, !canContinue);
            ValidateName();
        }

        void ContinueGame()
        {
            Connect(menuScreen, "Continuando la partida…",
                token => service.CreateAsync(nameField.value, token), savedGame);
        }

        void AskToCreate()
        {
            if (surfaceRoom.Save.Exists)
            {
                // El foco en Volver: pulsar Enter dos veces no borra nada.
                Show(confirmScreen, confirmBackButton);
            }
            else
            {
                CreateGame();
            }
        }

        void CreateGame()
        {
            Connect(menuScreen, "Creando partida…", token => service.CreateAsync(nameField.value, token));
        }

        void ValidateName()
        {
            var isValid = PlayerName.TryClean(nameField.value, out _);
            nameHint.EnableInClassList(HiddenClass, isValid);
            continueButton.SetEnabled(isValid && savedGame != null);
            createButton.SetEnabled(isValid);
            joinButton.SetEnabled(isValid);
        }

        void ValidateCode() => enterButton.SetEnabled(!string.IsNullOrWhiteSpace(codeField.value));

        void OnCodeKeyDown(KeyDownEvent keyEvent)
        {
            var isEnter = keyEvent.keyCode == KeyCode.Return || keyEvent.keyCode == KeyCode.KeypadEnter;
            if (isEnter && enterButton.enabledSelf)
            {
                JoinByCode();
            }
        }

        void JoinByCode()
        {
            Connect(joinScreen, "Entrando en la partida…",
                token => service.JoinByCodeAsync(nameField.value, codeField.value, token));
        }

        async UniTaskVoid LoadListAsync()
        {
            if (listRequest != null)
            {
                return;
            }

            using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            listRequest = request;
            ShowListStatus("Buscando partidas…");
            try
            {
                var sessions = await service.QueryAsync(request.Token);
                if (!request.IsCancellationRequested)
                {
                    ShowSessions(sessions);
                }
            }
            catch (OperationCanceledException)
            {
                // Se ha salido de la pantalla: no hay nada que mostrar.
            }
            catch (OnlineException exception)
            {
                if (!request.IsCancellationRequested)
                {
                    ShowListStatus(OnlineErrorText.ToSpanish(exception.Error));
                }
            }
            finally
            {
                // Puede haber ya otra carga en curso si se salió y se volvió a entrar.
                if (listRequest == request)
                {
                    listRequest = null;
                }
            }
        }

        void CancelList()
        {
            listRequest?.Cancel();
            listRequest = null;
        }

        void ShowListStatus(string text)
        {
            sessionList.Clear();
            sessionList.AddToClassList(HiddenClass);
            listStatus.text = text;
            listStatus.RemoveFromClassList(HiddenClass);
        }

        void ShowSessions(IList<ISessionInfo> sessions)
        {
            if (sessions.Count == 0)
            {
                ShowListStatus("No hay partidas abiertas. Crea una o pulsa Actualizar.");
                return;
            }

            foreach (var session in sessions)
            {
                sessionList.Add(CreateRow(session));
            }

            sessionList.RemoveFromClassList(HiddenClass);
            listStatus.AddToClassList(HiddenClass);
        }

        Button CreateRow(ISessionInfo session)
        {
            var row = new Button(() => Connect(joinScreen, "Entrando en la partida…",
                token => service.JoinByIdAsync(nameField.value, session.Id, token)))
            {
                enableRichText = false,
                text = $"{session.Name} · {session.MaxPlayers - session.AvailableSlots}/{session.MaxPlayers}"
            };
            row.AddToClassList("button");
            row.AddToClassList("session-row");
            row.RegisterCallback<FocusEvent>(_ => sessionList.ScrollTo(row));
            return row;
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // Conexión

        /// <param name="toContinue">La partida guardada con la que se crea. Null al unirse o si es nueva.</param>
        void Connect(VisualElement origin, string text, Func<CancellationToken, UniTask> attempt, SaveData toContinue = null)
        {
            originScreen = origin;
            lastAttempt = () =>
            {
                surfaceRoom.ToContinue = toContinue;
                ConnectAsync(text, attempt).Forget();
            };
            lastAttempt();
        }

        async UniTaskVoid ConnectAsync(string text, Func<CancellationToken, UniTask> attempt)
        {
            if (connection != null)
            {
                return;
            }

            var disabled = lifetime.Token;
            using var source = CancellationTokenSource.CreateLinkedTokenSource(disabled);
            connection = source;
            roomEndedError = null;
            connectingText.text = text;
            cancelButton.SetEnabled(true);
            Show(connectingScreen, cancelButton);

            var error = await TryConnectAsync(attempt, source.Token);
            var isConnected = error == null && !source.IsCancellationRequested
                && service.Stage == ConnectionStage.InRoom;
            if (!isConnected)
            {
                // Tras crear la sala puede fallar su apertura, o llegar tarde la cancelación.
                await LeaveRoomAsync();
                RecoverSave();
            }

            if (disabled.IsCancellationRequested)
            {
                return;
            }

            connection = null;
            if (isConnected)
            {
                // La partida nueva ya está abierta: la anterior se pierde ahora y no antes.
                if (service.IsHost && surfaceRoom.ToContinue == null)
                {
                    surfaceRoom.Save.Delete();
                }

                ShowRoom();
            }
            else if (source.IsCancellationRequested)
            {
                ShowOrigin();
            }
            else if (roomEndedError.HasValue)
            {
                ShowRoomEnded(roomEndedError.Value);
            }
            else
            {
                // Repetir el mismo intento no arregla un código erróneo ni una versión distinta.
                var canRetry = error != OnlineError.SessionNotFound && error != OnlineError.VersionMismatch;
                ShowError(error ?? OnlineError.Unknown, canRetry);
            }
        }

        // Mientras se conectaba, la partida continuada pudo terminar y borrarse. Si no se llegó a entrar, no cuenta.
        void RecoverSave()
        {
            if (surfaceRoom.ToContinue != null && !surfaceRoom.Save.Exists)
            {
                surfaceRoom.Save.TryWrite(surfaceRoom.ToContinue);
            }
        }

        async UniTask<OnlineError?> TryConnectAsync(Func<CancellationToken, UniTask> attempt, CancellationToken token)
        {
            try
            {
                await attempt(token);

                // La sala se muestra, y el anfitrión la abre, cuando el muelle y el avatar propio están listos.
                await UniTask.WaitUntil(() => service.IsPlayerReady || service.Stage != ConnectionStage.InRoom,
                    cancellationToken: token);
                token.ThrowIfCancellationRequested();
                if (service.Stage == ConnectionStage.InRoom && service.IsHost)
                {
                    await service.OpenAsync();
                }

                return null;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return null;
            }
            catch (OnlineException exception)
            {
                return exception.Error;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return OnlineError.Unknown;
            }
        }

        void CancelConnection()
        {
            if (connection == null || connection.IsCancellationRequested)
            {
                return;
            }

            cancelButton.SetEnabled(false);
            connectingText.text = "Cancelando…";
            connection.Cancel();
        }

        // Sala

        void ShowRoom()
        {
            SetLeaving(false);
            RefreshRoom();
            Play();
        }

        void Play() => Show(null, background);

        void Pause() => Show(roomScreen, resumeButton);

        void OnStoreToggled(bool isOpen) => ToggleStation(store, storeScreen, isOpen);

        void OnSuitsToggled(bool isOpen) => ToggleStation(suits, suitScreen, isOpen);

        void OnKitchenToggled(bool isOpen) => ToggleStation(kitchen, kitchenScreen, isOpen);

        // Se cierran solas en varios casos: solo se vuelve a jugar si aún era la pantalla visible.
        void ToggleStation(StationPanel panel, VisualElement screen, bool isOpen)
        {
            if (!isOpen)
            {
                if (currentScreen == screen)
                {
                    Play();
                }
            }
            else if (currentScreen == null)
            {
                Show(screen, panel.FirstButton);
            }
            else
            {
                panel.Close();
            }
        }

        void RefreshRoom()
        {
            // Si la sala se cae, el código y el nombre desaparecen antes de que llegue Ended.
            if (service.Stage != ConnectionStage.InRoom)
            {
                // Jugando o en una estación, se quedaría en negro hasta que llegue Ended.
                if (currentScreen == null || IsStation(currentScreen))
                {
                    Pause();
                }

                SetLeaving(true);
                return;
            }

            roomName.text = service.RoomName;
            roomCode.text = service.Code;
            hudCode.text = $"Código: {service.Code}";
            playerCount.text = hudPlayers.text = $"Jugadores: {service.PlayerCount}/{service.MaxPlayers}";
        }

        void SetLeaving(bool isLeaving)
        {
            resumeButton.SetEnabled(!isLeaving);
            copyButton.SetEnabled(!isLeaving);
            leaveButton.SetEnabled(!isLeaving);
            newGameButton.SetEnabled(!isLeaving);
            endLeaveButton.SetEnabled(!isLeaving);

            if (isLeaving)
            {
                leaveButton.text = "Saliendo…";
            }
            else
            {
                leaveButton.text = service.IsHost ? "Cerrar la partida para todos" : "Salir de la partida";
            }

            endLeaveButton.text = leaveButton.text;
        }

        void CopyCode()
        {
            GUIUtility.systemCopyBuffer = roomCode.text;
            copyButton.text = "Copiado";
            copyTextReset.ExecuteLater(CopiedMessageMs);
        }

        async UniTaskVoid LeaveAsync()
        {
            var disabled = lifetime.Token;
            SetLeaving(true);
            await LeaveRoomAsync();

            // Si la sala se cayó a la vez, OnRoomEnded ya ha mostrado el motivo.
            if (!disabled.IsCancellationRequested && (currentScreen == roomScreen || currentScreen == endScreen))
            {
                ShowMenu();
            }
        }

        // Fin de la partida

        // Según el estado y no con un aviso: quien entra con la partida terminada también lo ve.
        void RefreshMatch()
        {
            var match = expedition.Match;
            var isLeaving = service.Stage != ConnectionStage.InRoom || !leaveButton.enabledSelf;
            if (match == null || isLeaving || match.IsDestructing)
            {
                return;
            }

            var isEnded = match.Info.Phase == MatchPhase.Ended;
            if (isEnded && currentScreen != endScreen)
            {
                ShowEnd(match);
            }
            else if (!isEnded && currentScreen == endScreen)
            {
                Play();
            }
        }

        void ShowEnd(MatchController match)
        {
            var info = match.Info;
            var playerName = info.Names.ToString();
            endLastDeath.text = info.IsDestroyed
                ? ExpeditionHudText.Destroyed(playerName, info.DeathDepth)
                : ExpeditionHudText.LastDeath(playerName, info.DeathDepth);
            endWheels.text = ExpeditionHudText.FinalCogs(info.Cogs);

            // «No queda nadie con vida»: tras una destrucción puede haberlos.
            endReason.EnableInClassList(HiddenClass, info.IsDestroyed);

            // Puede no haber muerto nadie: los vivos se fueron y no volvieron.
            endLastDeath.EnableInClassList(HiddenClass, !info.IsDestroyed && playerName.Length == 0);
            newGameButton.EnableInClassList(HiddenClass, !match.IsServer);
            endWaiting.EnableInClassList(HiddenClass, match.IsServer);
            Show(endScreen, match.IsServer ? newGameButton : endLeaveButton);
        }

        void StartNewGame()
        {
            SetPreparing(true);

            // En la siguiente actualización, con el texto ya puesto. Si falla, la pantalla sigue y se puede repetir.
            endScreen.schedule.Execute(() =>
            {
                SetPreparing(false);
                expedition.Match.StartNewGame();
            });
        }

        void SetPreparing(bool isPreparing)
        {
            newGameButton.text = isPreparing ? "Preparando…" : "Nueva partida";
            newGameButton.SetEnabled(!isPreparing);
            endLeaveButton.SetEnabled(!isPreparing);
        }

        // LeaveAsync vuelve al instante si la sala ya se estaba cerrando: hay que esperar a que termine.
        async UniTask LeaveRoomAsync()
        {
            await service.LeaveAsync();
            await UniTask.WaitUntil(() => service == null || service.Stage == ConnectionStage.Idle);
        }

        void OnRoomEnded(OnlineError error)
        {
            // Durante la conexión también llega la excepción: ConnectAsync muestra un solo mensaje.
            if (connection != null)
            {
                roomEndedError = error;
                return;
            }

            ShowRoomEnded(error);
        }

        void ShowRoomEnded(OnlineError error)
        {
            originScreen = menuScreen;
            ShowError(error, canRetry: false);
        }
    }
}
