using System;
using System.Globalization;
using System.Text;

namespace Game.Shared
{
    /// <summary>Monta uma linha JSON de telemetria (um objeto por linha, formato JSON Lines). Sem dependências.</summary>
    public static class TelemetryJson
    {
        /// <summary>
        /// {"t":12.34,"ev":"loot_pickup","jogador":0,...}. <paramref name="fields"/> alterna chave e valor.
        /// Valores: string, número, bool, null ou int[] (vira lista).
        /// </summary>
        public static string Line(string ev, double time, params object[] fields)
        {
            var sb = new StringBuilder(128);
            sb.Append("{\"t\":").Append(time.ToString("0.###", CultureInfo.InvariantCulture));
            sb.Append(",\"ev\":");
            AppendString(sb, ev);
            for (int i = 0; i + 1 < fields.Length; i += 2)
            {
                sb.Append(',');
                AppendString(sb, Convert.ToString(fields[i], CultureInfo.InvariantCulture));
                sb.Append(':');
                AppendValue(sb, fields[i + 1]);
            }
            sb.Append('}');
            return sb.ToString();
        }

        /// <summary>Família da arma, para o resumo: corpo_a_corpo, magia, monstro, armadilha ou outro.</summary>
        public static string WeaponFamily(string weapon) => weapon switch
        {
            "espada" => "corpo_a_corpo",
            "cajado" or "bola_de_fogo" or "pergaminho_fogo" or "rajada_de_gelo" => "magia",
            "esqueleto_guerreiro" or "esqueleto_arqueiro" => "monstro",
            "espinhos" => "armadilha",
            _ => "outro",
        };

        private static void AppendValue(StringBuilder sb, object v)
        {
            switch (v)
            {
                case null: sb.Append("null"); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case string s: AppendString(sb, s); break;
                case float f: sb.Append(f.ToString("0.###", CultureInfo.InvariantCulture)); break;
                case double d: sb.Append(d.ToString("0.###", CultureInfo.InvariantCulture)); break;
                case int[] arr:
                    sb.Append('[');
                    for (int i = 0; i < arr.Length; i++)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append(arr[i].ToString(CultureInfo.InvariantCulture));
                    }
                    sb.Append(']');
                    break;
                case IFormattable n: sb.Append(n.ToString(null, CultureInfo.InvariantCulture)); break;
                default: AppendString(sb, v.ToString()); break;
            }
        }

        private static void AppendString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s ?? string.Empty)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
