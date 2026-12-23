using System.Globalization;
using System.Text;

namespace Submarine.Online
{
    /// <summary>Limpia y valida el nombre visible. La usan el menú y el anfitrión.</summary>
    public static class PlayerName
    {
        public const int MaxLength = 16;

        public static bool TryClean(string raw, out string clean)
        {
            clean = string.Empty;
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            var builder = new StringBuilder(raw.Length);
            var hasVisibleCharacter = false;
            foreach (var character in raw)
            {
                if (char.IsControl(character))
                {
                    continue;
                }

                builder.Append(character);
                hasVisibleCharacter |= !char.IsWhiteSpace(character)
                    && char.GetUnicodeCategory(character) != UnicodeCategory.Format;
            }

            var candidate = builder.ToString().Trim();
            if (!hasVisibleCharacter || candidate.Length > MaxLength)
            {
                return false;
            }

            clean = candidate;
            return true;
        }

        public static byte[] ToPayload(string cleanName) => Encoding.UTF8.GetBytes(cleanName);

        public static bool TryReadPayload(byte[] payload, out string clean)
        {
            clean = string.Empty;
            return payload != null && TryClean(Encoding.UTF8.GetString(payload), out clean);
        }
    }
}
