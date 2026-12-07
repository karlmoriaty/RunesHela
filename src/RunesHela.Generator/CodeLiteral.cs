using System.Text;

namespace RunesHela.Generator;

internal static class CodeLiteral
{
    public static string String(string karlValue)
    {
        var karl00 = new StringBuilder(karlValue.Length + 2);
        karl00.Append('"');

        foreach (var karl0 in karlValue)
        {
            switch (karl0)
            {
                case '\\':
                    karl00.Append("\\\\");
                    break;
                case '"':
                    karl00.Append("\\\"");
                    break;
                case '\0':
                    karl00.Append("\\0");
                    break;
                case '\r':
                    karl00.Append("\\r");
                    break;
                case '\n':
                    karl00.Append("\\n");
                    break;
                case '\t':
                    karl00.Append("\\t");
                    break;
                default:
                    if (karl0 < ' ')
                    {
                        karl00.Append("\\u");
                        karl00.Append(((int)karl0).ToString("x4"));
                    }
                    else
                    {
                        karl00.Append(karl0);
                    }

                    break;
            }
        }

        karl00.Append('"');
        return karl00.ToString();
    }

    public static string Char(char karlValue)
    {
        return karlValue switch
        {
            '\\' => "'\\\\'",
            '\'' => "'\\''",
            '\0' => "'\\0'",
            '\r' => "'\\r'",
            '\n' => "'\\n'",
            '\t' => "'\\t'",
            _ => karlValue < ' '
                ? "'\\u" + ((int)karlValue).ToString("x4") + "'"
                : "'" + karlValue + "'",
        };
    }
}
