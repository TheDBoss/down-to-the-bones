using System.Text;

namespace Game.Shared
{
    /// <summary>Limpa o nome que o jogador digitou: sem quebras de linha ou marcação, no máximo 16 letras.</summary>
    public static class NameRules
    {
        public const int MaxLength = 16;

        public static string Clean(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var sb = new StringBuilder(MaxLength);
            foreach (char c in name.Trim())
            {
                if (sb.Length >= MaxLength) break;
                if (char.IsControl(c) || c == '<' || c == '>') continue;
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }
    }
}
