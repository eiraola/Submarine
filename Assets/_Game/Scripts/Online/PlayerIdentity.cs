using System;
using System.Text;

namespace Submarine.Online
{
    /// <summary>Quién se conecta. El identificador es el mismo cada vez que vuelve; el nombre es el visible.</summary>
    public readonly struct PlayerIdentity
    {
        // No puede aparecer en el nombre: PlayerName quita los caracteres de control.
        const char Separator = '\n';

        public readonly string Id;
        public readonly string Name;

        PlayerIdentity(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public static byte[] ToPayload(string id, string cleanName) => PlayerName.ToPayload(id + Separator + cleanName);

        public static bool TryReadPayload(byte[] payload, out PlayerIdentity identity)
        {
            identity = default;
            var separator = payload == null ? -1 : Array.IndexOf(payload, (byte)Separator);
            if (separator <= 0 || !PlayerName.TryReadPayload(payload[(separator + 1)..], out var name))
            {
                return false;
            }

            identity = new PlayerIdentity(Encoding.UTF8.GetString(payload, 0, separator), name);
            return true;
        }
    }
}
