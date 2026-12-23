using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;

namespace Submarine.Online
{
    /// <summary>Inicializa los servicios de Unity y entra con una cuenta anónima. Se puede repetir tras un fallo.</summary>
    public sealed class ServicesBootstrap
    {
        const string ProfileArgument = "-perfil";

        Task preparation;

        public async UniTask EnsureReadyAsync(CancellationToken cancellationToken)
        {
            if (preparation == null || preparation.IsCompleted)
            {
                preparation = PrepareAsync();
            }

            // Cancelar solo deja de esperar. El siguiente intento reutiliza la operación en curso.
            await preparation.AsUniTask().AttachExternalCancellation(cancellationToken);
        }

        static async Task PrepareAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions();
                var profile = GetProfile();
                if (!string.IsNullOrEmpty(profile))
                {
                    options.SetProfile(profile);
                }

                await UnityServices.InitializeAsync(options);
            }

            // Con el token caducado, IsSignedIn sigue siendo cierto.
            if (!AuthenticationService.Instance.IsAuthorized)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }

        // Dos copias en el mismo PC necesitan perfiles distintos para no compartir identidad.
        static string GetProfile()
        {
            var arguments = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(arguments, ProfileArgument);
            return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
        }
    }
}
