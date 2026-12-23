using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Submarine.Online;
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
        const string InRoomClass = "root--room";
        const long RoomRefreshMs = 500;
        const long CopiedMessageMs = 2000;

        [SerializeField] UIDocument document;
        [SerializeField] SessionService service;

        VisualElement background, menuScreen, joinScreen, connectingScreen, errorScreen, roomScreen;
        VisualElement currentScreen, originScreen;
        TextField nameField, codeField;
        Label nameHint, listStatus, connectingText, errorText, roomName, roomCode, playerCount, hudCode, hudPlayers;
        Button createButton, joinButton, enterButton, cancelButton, retryButton, errorBackButton, copyButton, resumeButton, leaveButton;
        ScrollView sessionList;
        IVisualElementScheduledItem roomRefresh, copyTextReset;

        CancellationTokenSource lifetime;
        CancellationTokenSource connection;
        CancellationTokenSource listRequest;
        Action lastAttempt;
        OnlineError? roomEndedError;

        void OnEnable()
        {
            lifetime = new CancellationTokenSource();
            FindElements(document.rootVisualElement);
            ConnectElements(document.rootVisualElement);
            service.Ended += OnRoomEnded;

            ValidateName();
            ValidateCode();
            ShowMenu();
        }

        void OnDisable()
        {
            service.Ended -= OnRoomEnded;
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
            createButton = root.Q<Button>("createButton");
            joinButton = root.Q<Button>("joinButton");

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
        }

        void ConnectElements(VisualElement root)
        {
            nameField.RegisterValueChangedCallback(_ => ValidateName());
            createButton.clicked += () => Connect(menuScreen, "Creando partida…",
                token => service.CreateAsync(nameField.value, token));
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
            copyTextReset = copyButton.schedule.Execute(() => copyButton.text = "Copiar código");

            // SessionService no avisa de los cambios de jugadores, código ni estado.
            roomRefresh = roomScreen.schedule.Execute(RefreshRoom).Every(RoomRefreshMs);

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
            var isInRoom = isPlaying || screen == roomScreen;
            background.EnableInClassList(InRoomClass, isInRoom);
            SetPlayerControl(isPlaying);

            menuScreen.EnableInClassList(HiddenClass, screen != menuScreen);
            joinScreen.EnableInClassList(HiddenClass, screen != joinScreen);
            connectingScreen.EnableInClassList(HiddenClass, screen != connectingScreen);
            errorScreen.EnableInClassList(HiddenClass, screen != errorScreen);
            roomScreen.EnableInClassList(HiddenClass, screen != roomScreen);

            if (screen != joinScreen)
            {
                CancelList();
            }

            if (isInRoom)
            {
                roomRefresh.Resume();
            }
            else
            {
                roomRefresh.Pause();
            }

            // Un elemento recién mostrado no acepta el foco hasta la siguiente actualización.
            focus.schedule.Execute(() => focus.Focus());
        }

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

        void ShowMenu() => Show(menuScreen, nameField);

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
            if (currentScreen == joinScreen)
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

        void ValidateName()
        {
            var isValid = PlayerName.TryClean(nameField.value, out _);
            nameHint.EnableInClassList(HiddenClass, isValid);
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

        void Connect(VisualElement origin, string text, Func<CancellationToken, UniTask> attempt)
        {
            originScreen = origin;
            lastAttempt = () => ConnectAsync(text, attempt).Forget();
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
            }

            if (disabled.IsCancellationRequested)
            {
                return;
            }

            connection = null;
            if (isConnected)
            {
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

        void RefreshRoom()
        {
            // Si la sala se cae, el código y el nombre desaparecen antes de que llegue Ended.
            if (service.Stage != ConnectionStage.InRoom)
            {
                // Jugando, se quedaría en negro y con el cursor bloqueado hasta que llegue Ended.
                if (currentScreen == null)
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
            leaveButton.text = isLeaving ? "Saliendo…" : "Salir de la partida";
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
            if (!disabled.IsCancellationRequested && currentScreen == roomScreen)
            {
                ShowMenu();
            }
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
