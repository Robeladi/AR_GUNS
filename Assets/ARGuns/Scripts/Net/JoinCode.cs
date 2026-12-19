using System.Net;
using System.Text;

namespace ARGuns
{
    /// <summary>
    /// Codice partita: l'indirizzo IPv4 dell'host scritto in 7 caratteri facili da dettare
    /// (es. "K3F-9QAB"). Niente server esterni: il codice contiene direttamente l'indirizzo.
    /// Si può sempre scrivere anche l'IP con i punti.
    /// </summary>
    public static class JoinCode
    {
        // Alfabeto senza caratteri ambigui (niente I, L, O, U).
        const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        public static string FromIp(string ip)
        {
            if (!IPAddress.TryParse(ip, out var a)) return "";
            byte[] b = a.GetAddressBytes();
            if (b.Length != 4) return "";
            uint v = ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
            var sb = new StringBuilder();
            for (int i = 0; i < 7; i++) { sb.Insert(0, Alphabet[(int)(v & 31)]); v >>= 5; }
            return sb.ToString(0, 3) + "-" + sb.ToString(3, 4);
        }

        /// <summary>Accetta un codice (con o senza trattino, maiuscole o minuscole) oppure un IP con i punti.</summary>
        public static bool TryParse(string text, out string ip)
        {
            ip = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            if (text.Contains(".")) { if (IPAddress.TryParse(text, out _)) { ip = text; return true; } return false; }
            var clean = new StringBuilder();
            foreach (char ch in text.ToUpperInvariant())
            {
                char c = ch == 'O' ? '0' : ch == 'I' || ch == 'L' ? '1' : ch;
                if (c == '-' || c == ' ') continue;
                if (Alphabet.IndexOf(c) < 0) return false;
                clean.Append(c);
            }
            if (clean.Length != 7) return false;
            ulong v = 0;
            foreach (char c in clean.ToString()) v = (v << 5) | (uint)Alphabet.IndexOf(c);
            if (v > uint.MaxValue) return false;
            ip = $"{(v >> 24) & 255}.{(v >> 16) & 255}.{(v >> 8) & 255}.{v & 255}";
            return true;
        }
    }
}
