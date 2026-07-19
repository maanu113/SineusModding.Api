using System.Text;

namespace SineusModding.Api
{
    /// <summary>
    /// Expands a user-editable template string containing [tokenName] placeholders
    /// (see <see cref="StatTokens"/>) into live text, e.g.
    /// "Damage: [DamageModifier]\nSpeed: [MovementSpeed]" -&gt;
    /// "Damage: 108%\nSpeed: 7.6".
    /// Unknown tokens are left as-is (e.g. "[notAToken]") so template authors
    /// can spot typos instead of silently losing a line.
    /// </summary>
    public static class StatTemplate
    {
        public static string Render(string template)
        {
            if (string.IsNullOrEmpty(template))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(template.Length + 32);
            int i = 0;
            while (i < template.Length)
            {
                char c = template[i];
                if (c == '[')
                {
                    int close = template.IndexOf(']', i + 1);
                    if (close > i)
                    {
                        string tokenName = template.Substring(i + 1, close - i - 1);
                        if (StatTokens.TryResolve(tokenName, out string value))
                        {
                            sb.Append(value);
                            i = close + 1;
                            continue;
                        }
                    }
                }

                sb.Append(c);
                i++;
            }

            return sb.ToString();
        }
    }
}
