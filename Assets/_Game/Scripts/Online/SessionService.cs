using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace Submarine.Online
{
    public enum ConnectionStage
    {
        Idle,
        Connecting,
        InRoom,
        Leaving
    }

    /// <summary>
    /// Única clase que crea, encuentra, une y cierra sesiones. Multiplayer Services arranca y detiene Netcode.
    /// </summary>
    public sealed class SessionService : MonoBehaviour
    {
        const string VersionProperty = "version";
        const int ListSize = 20;
        const float NetworkStopTimeout = 5f;
        const float CloseRetryDelay = 5f;
        const float DroppedPlayerGrace = 5f;

        [SerializeField] NetworkManager networkManager;
        [SerializeField] OnlineSettings settings;

        readonly ServicesBootstrap services = new ServicesBootstrap();
        ISession session;
        bool networkStarted;

        public ConnectionStage Stage { get; private set; }
        public bool IsHost => session?.IsHost ?? false;
        public string Code => session?.Code;
        public string RoomName => session?.Name;
        public int PlayerCount => session?.PlayerCount ?? 0;
        public int MaxPlayers => session?.MaxPlayers ?? settings.MaxPlayers;

        /// <summary>Este jugador ya tiene su avatar en la sala.</summary>
        public bool IsPlayerReady => networkManager.IsConnectedClient && networkManager.LocalClient.PlayerObject != null;

        /// <summary>La sala ha terminado sin que este jugador lo pidiera. Se emite una vez por sala.</summary>
        public event Action<OnlineError> Ended;

        void OnEnable()
        {
            networkManager.OnClientStarted += OnClientStarted;
            networkManager.OnClientStopped += OnClientStopped;
            networkManager.OnConnectionEvent += OnConnectionEvent;
        }

        void OnDisable()
        {
            if (networkManager == null)
            {
                return;
            }

            networkManager.OnClientStarted -= OnClientStarted;
            networkManager.OnClientStopped -= OnClientStopped;
            networkManager.OnConnectionEvent -= OnConnectionEvent;
        }

        /// <summary>Crea la sesión bloqueada. Nadie puede entrar hasta llamar a <see cref="OpenAsync"/>.</summary>
        public UniTask CreateAsync(string playerName, CancellationToken cancellationToken)
        {
            return EnterAsync(playerName, async (name, token) =>
            {
                var options = new SessionOptions
                {
                    Name = $"Partida de {name}",
                    MaxPlayers = settings.MaxPlayers,
                    IsLocked = true,
                    SessionProperties = new Dictionary<string, SessionProperty>
                    {
                        [VersionProperty] = new SessionProperty(settings.Version.ToString(),
                            VisibilityPropertyOptions.Public, PropertyIndex.String1)
                    }
                }.WithRelayNetwork().WithPlayerMapping();

                return await MultiplayerService.Instance.CreateSessionAsync(options, token);
            }, cancellationToken);
        }

        public UniTask JoinByCodeAsync(string playerName, string code, CancellationToken cancellationToken)
        {
            var cleanCode = (code ?? string.Empty).Trim().ToUpperInvariant();
            if (cleanCode.Length == 0)
            {
                throw new OnlineException(OnlineError.SessionNotFound);
            }

            return EnterAsync(playerName, async (_, token) =>
                await MultiplayerService.Instance.JoinSessionByCodeAsync(cleanCode, JoinOptions(), token), cancellationToken);
        }

        public UniTask JoinByIdAsync(string playerName, string sessionId, CancellationToken cancellationToken)
        {
            return EnterAsync(playerName, async (_, token) =>
                await MultiplayerService.Instance.JoinSessionByIdAsync(sessionId, JoinOptions(), token), cancellationToken);
        }

        /// <summary>Partidas abiertas, con plazas libres y de la misma versión.</summary>
        public async UniTask<IList<ISessionInfo>> QueryAsync(CancellationToken cancellationToken)
        {
            try
            {
                await services.EnsureReadyAsync(cancellationToken);
                var options = new QuerySessionsOptions
                {
                    Count = ListSize,
                    FilterOptions = new List<FilterOption>
                    {
                        new FilterOption(FilterField.AvailableSlots, "0", FilterOperation.Greater),
                        new FilterOption(FilterField.IsLocked, "false", FilterOperation.Equal),
                        new FilterOption(FilterField.StringIndex1, settings.Version.ToString(), FilterOperation.Equal)
                    },
                    SortOptions = new List<SortOption> { new SortOption(SortOrder.Descending, SortField.CreationTime) }
                };
                var results = await MultiplayerService.Instance.QuerySessionsAsync(options, cancellationToken);
                return results.Sessions;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw Report(exception, null);
            }
        }

        /// <summary>Permite la entrada de otros jugadores. Solo para el anfitrión, con la sala ya preparada.</summary>
        public async UniTask OpenAsync()
        {
            if (Stage != ConnectionStage.InRoom || !IsHost)
            {
                throw new InvalidOperationException("Solo el anfitrión puede abrir una sala en curso.");
            }

            try
            {
                var host = session.AsHost();
                host.IsLocked = false;
                await host.SavePropertiesAsync();
            }
            catch (Exception exception)
            {
                throw Report(exception, null);
            }
        }

        public async UniTask LeaveAsync()
        {
            if (Stage != ConnectionStage.InRoom)
            {
                return;
            }

            Stage = ConnectionStage.Leaving;
            await CloseRoomAsync();
            Stage = ConnectionStage.Idle;
        }

        async UniTask EnterAsync(string playerName,
            Func<string, CancellationToken, UniTask<ISession>> enter, CancellationToken cancellationToken)
        {
            if (Stage != ConnectionStage.Idle)
            {
                throw new InvalidOperationException($"No se puede entrar en una sala en el estado {Stage}.");
            }

            if (!PlayerName.TryClean(playerName, out var cleanName))
            {
                throw new OnlineException(OnlineError.InvalidName);
            }

            Stage = ConnectionStage.Connecting;
            networkStarted = false;
            try
            {
                await services.EnsureReadyAsync(cancellationToken);
                networkManager.NetworkConfig.ProtocolVersion = settings.Version;
                networkManager.NetworkConfig.ConnectionData =
                    PlayerIdentity.ToPayload(AuthenticationService.Instance.PlayerId, cleanName);

                session = await enter(cleanName, cancellationToken);
                Subscribe(session);

                // La conexión puede caerse mientras el servicio guarda los últimos datos.
                if (!networkManager.IsConnectedClient || session.State != SessionState.Connected)
                {
                    var error = OnlineErrorMapper.FromDisconnection(networkManager.DisconnectReason);
                    await CloseRoomAsync();
                    throw new OnlineException(error);
                }

                Stage = ConnectionStage.InRoom;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                await WaitForNetworkStopAsync();
                Stage = ConnectionStage.Idle;
                throw;
            }
            catch (Exception exception)
            {
                // Netcode borra el motivo al arrancar: si no arrancó, el texto sería de un intento anterior.
                var reason = networkStarted ? networkManager.DisconnectReason : null;
                await WaitForNetworkStopAsync();
                Stage = ConnectionStage.Idle;
                throw Report(exception, reason);
            }
        }

        static JoinSessionOptions JoinOptions() => new JoinSessionOptions().WithPlayerMapping();

        static OnlineException Report(Exception exception, string disconnectReason)
        {
            Debug.LogWarning($"[Online] {exception}\nMotivo de Netcode: {disconnectReason}");
            return exception as OnlineException
                ?? new OnlineException(OnlineErrorMapper.FromException(exception, disconnectReason), exception);
        }

        void Subscribe(ISession target)
        {
            target.Deleted += OnSessionDeleted;
            target.RemovedFromSession += OnRemovedFromSession;
        }

        void Unsubscribe(ISession target)
        {
            target.Deleted -= OnSessionDeleted;
            target.RemovedFromSession -= OnRemovedFromSession;
        }

        void OnClientStarted() => networkStarted = true;

        void OnClientStopped(bool wasHost) =>
            EndRoom(OnlineErrorMapper.FromDisconnection(networkManager.DisconnectReason));

        void OnSessionDeleted() => EndRoom(OnlineError.HostLeft);

        void OnRemovedFromSession() => EndRoom(OnlineError.ConnectionLost, alreadyRemoved: true);

        // Netcode y el servicio pueden avisar de la misma salida: solo cuenta la primera señal.
        void EndRoom(OnlineError error, bool alreadyRemoved = false)
        {
            if (Stage != ConnectionStage.InRoom)
            {
                return;
            }

            Stage = ConnectionStage.Leaving;
            EndRoomAsync(error, alreadyRemoved).Forget();
        }

        async UniTaskVoid EndRoomAsync(OnlineError error, bool alreadyRemoved)
        {
            await CloseRoomAsync(alreadyRemoved);
            Stage = ConnectionStage.Idle;
            Ended?.Invoke(error);
        }

        async UniTask CloseRoomAsync(bool alreadyRemoved = false)
        {
            var closing = session;
            session = null;

            if (closing != null)
            {
                Unsubscribe(closing);

                // Si el servicio ya nos retiró, el SDK hace su propia limpieza.
                if (!alreadyRemoved && !await TryCloseSessionAsync(closing))
                {
                    RetryCloseAsync(closing).Forget();
                }
            }

            await WaitForNetworkStopAsync();
        }

        // El anfitrión borra la sesión: si solo la abandonara, el servicio nombraría anfitrión a otro sin red.
        static async UniTask<bool> TryCloseSessionAsync(ISession target)
        {
            try
            {
                if (target.IsHost)
                {
                    await target.AsHost().DeleteAsync();
                }
                else
                {
                    await target.LeaveAsync();
                }

                return true;
            }
            catch (SessionException exception) when (IsAlreadyClosed(exception.Error))
            {
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Online] No se pudo cerrar la sesión: {exception}");
                return false;
            }
        }

        // Una sesión sin cerrar seguiría en la lista mientras el juego esté abierto.
        async UniTaskVoid RetryCloseAsync(ISession target)
        {
            do
            {
                await UniTask.Delay(TimeSpan.FromSeconds(CloseRetryDelay), DelayType.UnscaledDeltaTime);
            }
            while (this != null && !await TryCloseSessionAsync(target));
        }

        static bool IsAlreadyClosed(SessionError error) =>
            error == SessionError.SessionNotFound
            || error == SessionError.SessionDeleted
            || error == SessionError.NotInLobby
            || error == SessionError.InvalidOperation;

        void OnConnectionEvent(NetworkManager manager, ConnectionEventData data)
        {
            var isDroppedClient = manager.IsServer
                && data.EventType == ConnectionEvent.ClientDisconnected
                && data.ClientId != NetworkManager.ServerClientId;

            if (isDroppedClient && Stage == ConnectionStage.InRoom)
            {
                FreeSeatAsync(session, data.ClientId).Forget();
            }
        }

        // La espera evita cruzarse con un jugador que está saliendo por su cuenta.
        async UniTaskVoid FreeSeatAsync(ISession room, ulong clientId)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(DroppedPlayerGrace), DelayType.UnscaledDeltaTime);

            // Si ha vuelto a entrar, su identificador de conexión ya es otro y este no se encuentra.
            if (this == null || room != session || Stage != ConnectionStage.InRoom
                || !room.TryGetPlayerId(clientId, out var playerId))
            {
                return;
            }

            try
            {
                await room.AsHost().RemovePlayerAsync(playerId);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Online] No se pudo liberar la plaza: {exception}");
            }
        }

        async UniTask WaitForNetworkStopAsync()
        {
            var deadline = Time.realtimeSinceStartup + NetworkStopTimeout;
            while (IsNetworkRunning() && Time.realtimeSinceStartup < deadline)
            {
                await UniTask.Yield();
            }

            if (IsNetworkRunning())
            {
                Debug.LogWarning("[Online] La red no se cerró a tiempo. Se cierra directamente.");
                networkManager.Shutdown();
            }
        }

        bool IsNetworkRunning() => this != null && networkManager != null
            && (networkManager.IsListening || networkManager.ShutdownInProgress);
    }
}
