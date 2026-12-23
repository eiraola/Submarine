using UnityEngine;

namespace Submarine.Online
{
    /// <summary>Valores online editables. Solo lectura durante la partida.</summary>
    [CreateAssetMenu(menuName = "Submarine/Online Settings", fileName = "OnlineSettings")]
    public sealed class OnlineSettings : ScriptableObject
    {
        [Tooltip("Plazas totales, con el anfitrión incluido.")]
        [SerializeField, Range(1, 4)] int maxPlayers = 4;

        [Tooltip("Súbelo cuando dos versiones del juego dejen de ser compatibles entre sí.")]
        [SerializeField] ushort version = 1;

        public int MaxPlayers => maxPlayers;
        public ushort Version => version;
    }
}
