using System;

namespace Submarine.Online
{
    /// <summary>Causas que el jugador puede entender. Los detalles técnicos van al registro.</summary>
    public enum OnlineError
    {
        Unknown,
        ServicesUnavailable,
        InvalidName,
        SessionNotFound,
        SessionFull,
        VersionMismatch,
        PreviousConnectionOpen,
        TooManyRequests,
        ConnectionFailed,
        HostLeft,
        ConnectionLost
    }

    public sealed class OnlineException : Exception
    {
        public OnlineError Error { get; }

        public OnlineException(OnlineError error, Exception inner = null)
            : base($"Error online: {error}", inner)
        {
            Error = error;
        }
    }

    public static class OnlineErrorText
    {
        public static string ToSpanish(OnlineError error)
        {
            switch (error)
            {
                case OnlineError.ServicesUnavailable: return "No se pudo conectar con los servicios online.";
                case OnlineError.InvalidName: return "El nombre debe tener entre 1 y 16 caracteres.";
                case OnlineError.SessionNotFound: return "Esa partida ya no existe o el código no es correcto.";
                case OnlineError.SessionFull: return "La partida está llena.";
                case OnlineError.VersionMismatch: return "Tu versión del juego no coincide con la del anfitrión.";
                case OnlineError.PreviousConnectionOpen: return "Tu conexión anterior aún se está cerrando. Vuelve a intentarlo en unos segundos.";
                case OnlineError.TooManyRequests: return "Espera un momento antes de reintentar.";
                case OnlineError.ConnectionFailed: return "No se pudo conectar con el anfitrión.";
                case OnlineError.HostLeft: return "El anfitrión ha cerrado la partida.";
                case OnlineError.ConnectionLost: return "Se ha perdido la conexión con la partida.";
                default: return "No se pudo completar la operación.";
            }
        }
    }
}
