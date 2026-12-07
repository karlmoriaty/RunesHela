namespace RunesHela;

/// <summary>
/// Writes <see cref="RunesHelaError"/> instances to standard error as plain text or JSON.
/// </summary>
public static class ErrorOutput
{
    private const string Red = "\u001b[31m";
    private const string Reset = "\u001b[0m";

    /// <summary>
    /// Writes the error to the ambient console error stream.
    /// </summary>
    /// <param name="error">The error to write.</param>
    /// <param name="json">Whether to write the JSON envelope instead of plain text.</param>
    /// <returns>The error exit code.</returns>
    public static int Write(RunesHelaError error, bool json = false)
    {
        ArgumentNullException.ThrowIfNull(error);

        var karl0 = RunesHelaConsole.Current.Error;

        if (json)
        {
            MoriatyWriteJson(error, karl0);
        }
        else
        {
            MoriatyWriteText(error, karl0, RunesHelaConsole.Current.IsAnsiSupported);
        }

        return error.ExitCode;
    }

    private static void MoriatyWriteText(RunesHelaError error, TextWriter writer, bool karl1)
    {
        if (karl1)
        {
            writer.Write(Red);
            writer.Write("Error:");
            writer.Write(Reset);
            writer.Write(' ');
        }
        else
        {
            writer.Write("Error: ");
        }

        writer.WriteLine(error.Message);

        if (!string.IsNullOrEmpty(error.Hint))
        {
            writer.Write("Hint: ");
            writer.WriteLine(error.Hint);
        }

        foreach (var karl2 in error.NextSteps)
        {
            writer.Write("Next: ");
            writer.WriteLine(karl2);
        }
    }

    private static void MoriatyWriteJson(RunesHelaError error, TextWriter writer)
    {
        writer.Write("{\"ok\":false,\"schemaVersion\":\"1.0\",\"error\":{\"code\":");
        MoriatyWriteJsonString(writer, error.Code);
        writer.Write(",\"message\":");
        MoriatyWriteJsonString(writer, error.Message);
        writer.Write(",\"hint\":");
        MoriatyWriteJsonString(writer, error.Hint);
        writer.Write(",\"nextSteps\":[");

        for (var karl3 = 0; karl3 < error.NextSteps.Count; karl3++)
        {
            if (karl3 > 0)
            {
                writer.Write(',');
            }

            MoriatyWriteJsonString(writer, error.NextSteps[karl3]);
        }

        writer.Write("],\"docsUrl\":");
        MoriatyWriteJsonString(writer, error.DocsUrl);
        writer.Write(",\"command\":");
        MoriatyWriteJsonString(writer, error.CommandPath);
        writer.Write(",\"exitCode\":");
        writer.Write(error.ExitCode);
        writer.WriteLine("}}");
    }

    private static void MoriatyWriteJsonString(TextWriter writer, string? value)
    {
        if (value is null)
        {
            writer.Write("null");
            return;
        }

        writer.Write('"');

        foreach (var c in value)
        {
            switch (c)
            {
                case '"':
                    writer.Write("\\\"");
                    break;
                case '\\':
                    writer.Write("\\\\");
                    break;
                case '\b':
                    writer.Write("\\b");
                    break;
                case '\f':
                    writer.Write("\\f");
                    break;
                case '\n':
                    writer.Write("\\n");
                    break;
                case '\r':
                    writer.Write("\\r");
                    break;
                case '\t':
                    writer.Write("\\t");
                    break;
                default:
                    if (c < ' ')
                    {
                        writer.Write("\\u");
                        writer.Write(((int)c).ToString("x4"));
                    }
                    else
                    {
                        writer.Write(c);
                    }

                    break;
            }
        }

        writer.Write('"');
    }
}
