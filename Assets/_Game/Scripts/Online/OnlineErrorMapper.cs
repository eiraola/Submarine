using System;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using Unity.Services.Relay;

namespace Submarine.Online
{
    /// <summary>Traduce errores de los servicios y motivos de desconexión de Netcode a <see cref="OnlineError"/>.</summary>
    public static class OnlineErrorMapper
    {
        public const string FullReason = "SUBMARINE_FULL";
        public const string AlreadyConnectedReason = "SUBMARINE_ALREADY_CONNECTED";

        /// <summary>Con la misma semilla le ha salido otro mapa: no tiene los mismos datos del juego.</summary>
        public const string DifferentMapReason = "SUBMARINE_DIFFERENT_MAP";

        // Texto que envía Netcode a los clientes cuando el anfitrión cierra la red.
        const string NetcodeHostShutdown = "host shutting down";

        // Texto que envía Netcode cuando el anfitrión rechaza la conexión sin un motivo propio.
        // En este juego eso ocurre cuando la configuración de red no coincide.
        const string NetcodeRejection = "disconnected by server";

        /// <param name="disconnectReason">Motivo de Netcode en este intento, o vacío si la red no llegó a arrancar.</param>
        public static OnlineError FromException(Exception exception, string disconnectReason)
        {
            if (TryFromReason(disconnectReason, out var error))
            {
                return error;
            }

            switch (exception)
            {
                case OnlineException online:
                    return online.Error;
                case SessionException session:
                    return FromSession(session);
                case RequestFailedException request when request.ErrorCode == CommonErrorCodes.TooManyRequests:
                    return OnlineError.TooManyRequests;
                case RequestFailedException _:
                case ServicesInitializationException _:
                    return OnlineError.ServicesUnavailable;
                default:
                    return OnlineError.Unknown;
            }
        }

        /// <summary>Causa de una desconexión cuando ya se estaba dentro de la sala.</summary>
        public static OnlineError FromDisconnection(string disconnectReason)
        {
            if (Contains(disconnectReason, DifferentMapReason))
            {
                return OnlineError.VersionMismatch;
            }

            return TryFromReason(disconnectReason, out var error) && error == OnlineError.HostLeft
                ? OnlineError.HostLeft
                : OnlineError.ConnectionLost;
        }

        static bool TryFromReason(string reason, out OnlineError error)
        {
            error = OnlineError.Unknown;
            if (Contains(reason, FullReason))
            {
                error = OnlineError.SessionFull;
            }
            else if (Contains(reason, AlreadyConnectedReason))
            {
                error = OnlineError.PreviousConnectionOpen;
            }
            else if (Contains(reason, NetcodeHostShutdown))
            {
                error = OnlineError.HostLeft;
            }
            else if (Contains(reason, NetcodeRejection) || Contains(reason, DifferentMapReason))
            {
                error = OnlineError.VersionMismatch;
            }

            return error != OnlineError.Unknown;
        }

        static OnlineError FromSession(SessionException exception)
        {
            switch (exception.Error)
            {
                case SessionError.SessionNotFound:
                case SessionError.SessionDeleted:
                    return OnlineError.SessionNotFound;
                case SessionError.SessionConflict:
                case SessionError.SessionTypeAlreadyExists:
                    return OnlineError.PreviousConnectionOpen;
                case SessionError.RateLimitExceeded:
                    return OnlineError.TooManyRequests;
                case SessionError.NetworkSetupFailed:
                case SessionError.NetworkManagerStartFailed:
                    return OnlineError.ConnectionFailed;
                case SessionError.Unknown when exception.InnerException is RelayServiceException relay:
                    return FromRelay(relay);
                case SessionError.Unknown:
                    return FromUnknownSessionText(exception.Message);
                default:
                    return OnlineError.Unknown;
            }
        }

        static OnlineError FromRelay(RelayServiceException exception)
        {
            switch (exception.Reason)
            {
                case RelayExceptionReason.NetworkError:
                    return OnlineError.ServicesUnavailable;
                case RelayExceptionReason.RateLimited:
                    return OnlineError.TooManyRequests;
                default:
                    return OnlineError.ConnectionFailed;
            }
        }

        // Multiplayer Services 2.6.0 no distingue estos casos con un código: solo queda el texto.
        // Pendiente de confirmar con las respuestas reales del servicio.
        static OnlineError FromUnknownSessionText(string message)
        {
            // Sin respuesta del servidor, el SDK escribe un código HTTP 0.
            if (Contains(message, "HTTP 0:") || Contains(message, "(0)"))
            {
                return OnlineError.ServicesUnavailable;
            }

            if (Contains(message, "full"))
            {
                return OnlineError.SessionFull;
            }

            return Contains(message, "code") ? OnlineError.SessionNotFound : OnlineError.Unknown;
        }

        static bool Contains(string text, string value) =>
            text != null && text.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
