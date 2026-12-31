using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace RunesHela;

/// <summary>
/// Expands <c>@file</c> response-file arguments before command-line parsing.
/// </summary>
public static class RunesHelaResponseFiles
{
    private const int MaxDepth = 8;
    private const int MaxArguments = 10000;
    private const long MaxFileBytes = 1024 * 1024;

    /// <summary>
    /// Expands response-file tokens in <paramref name="args"/>.
    /// A token starting with <c>@</c> names a UTF-8 file whose whitespace-separated tokens replace
    /// the token; <c>@@</c> escapes a literal leading <c>@</c>. Double quotes group tokens and
    /// support <c>\"</c> and <c>\\</c> escapes inside quotes. Nested response files resolve
    /// relative to the containing file; files may nest up to 8 levels and produce up to 10000
    /// arguments; each file is limited to 1 MiB.
    /// </summary>
    /// <param name="args">The original arguments.</param>
    /// <param name="expanded">The expanded arguments, or the original array when no response files are present.</param>
    /// <param name="error">A human-readable error when expansion fails; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when expansion succeeded.</returns>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static bool TryExpand(string[] args, out string[] expanded, out string? error)
    {
        ArgumentNullException.ThrowIfNull(args);
        error = null;

        if (!NeedsExpansion(args))
        {
            expanded = args;
            return true;
        }

        var result = new List<string>(args.Length);
        var activeFiles = new HashSet<string>(
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        if (!ExpandTokens(args, Environment.CurrentDirectory, 0, activeFiles, result, out error))
        {
            expanded = args;
            return false;
        }

        expanded = result.ToArray();
        return true;
    }

    private static bool NeedsExpansion(string[] args)
    {
        foreach (var arg in args)
        {
            if (arg.Length > 1 && arg[0] == '@')
            {
                return true;
            }
        }

        return false;
    }

    private static bool ExpandTokens(
        IEnumerable<string> tokens,
        string baseDirectory,
        int depth,
        HashSet<string> activeFiles,
        List<string> result,
        out string? error)
    {
        error = null;

        foreach (var token in tokens)
        {
            if (token.Length > 1 && token[0] == '@')
            {
                if (token[1] == '@')
                {
                    if (!AddArgument(result, token.Substring(1), out error))
                    {
                        return false;
                    }

                    continue;
                }

                var path = token.Substring(1);

                if (depth >= MaxDepth)
                {
                    error = "Response file nesting exceeds the maximum depth of "
                        + MaxDepth.ToString(CultureInfo.InvariantCulture) + ".";
                    return false;
                }

                string fullPath;

                try
                {
                    fullPath = Path.GetFullPath(path, baseDirectory);
                }
                catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
                {
                    error = "Invalid response file path '" + path + "'.";
                    return false;
                }

                if (activeFiles.Contains(fullPath))
                {
                    error = "Circular response file reference: '" + path + "'.";
                    return false;
                }

                FileInfo info;

                try
                {
                    info = new FileInfo(fullPath);
                }
                catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
                {
                    error = "Invalid response file path '" + path + "'.";
                    return false;
                }

                if (!info.Exists)
                {
                    error = "Response file '" + path + "' was not found.";
                    return false;
                }

                if (info.Length > MaxFileBytes)
                {
                    error = "Response file '" + path + "' exceeds the maximum size of "
                        + MaxFileBytes.ToString(CultureInfo.InvariantCulture) + " bytes.";
                    return false;
                }

                string content;

                try
                {
                    content = File.ReadAllText(fullPath, Encoding.UTF8);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
                {
                    error = "Response file '" + path + "' could not be read.";
                    return false;
                }

                if (content.Length > 0 && content[0] == '\uFEFF')
                {
                    content = content.Substring(1);
                }

                var nestedTokens = Tokenize(content, path, out var tokenizeError);

                if (nestedTokens is null)
                {
                    error = tokenizeError;
                    return false;
                }

                activeFiles.Add(fullPath);

                try
                {
                    var nestedBase = Path.GetDirectoryName(fullPath);

                    if (!ExpandTokens(
                            nestedTokens,
                            string.IsNullOrEmpty(nestedBase) ? baseDirectory : nestedBase,
                            depth + 1,
                            activeFiles,
                            result,
                            out error))
                    {
                        return false;
                    }
                }
                finally
                {
                    activeFiles.Remove(fullPath);
                }
            }
            else if (!AddArgument(result, token, out error))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AddArgument(List<string> result, string value, out string? error)
    {
        error = null;

        if (result.Count >= MaxArguments)
        {
            error = "Response file expansion exceeds the maximum of "
                + MaxArguments.ToString(CultureInfo.InvariantCulture) + " arguments.";
            return false;
        }

        result.Add(value);
        return true;
    }

    private static List<string>? Tokenize(string text, string displayPath, out string? error)
    {
        error = null;
        var tokens = new List<string>();
        var index = 0;

        while (index < text.Length)
        {
            while (index < text.Length && IsWhitespace(text[index]))
            {
                index++;
            }

            if (index >= text.Length)
            {
                break;
            }

            var builder = new StringBuilder();
            var inQuotes = false;

            while (index < text.Length)
            {
                var c = text[index];

                if (inQuotes)
                {
                    if (c == '\\' &&
                        index + 1 < text.Length &&
                        (text[index + 1] == '"' || text[index + 1] == '\\'))
                    {
                        builder.Append(text[index + 1]);
                        index += 2;
                        continue;
                    }

                    if (c == '"')
                    {
                        inQuotes = false;
                        index++;
                        continue;
                    }

                    builder.Append(c);
                    index++;
                    continue;
                }

                if (c == '"')
                {
                    inQuotes = true;
                    index++;
                    continue;
                }

                if (IsWhitespace(c))
                {
                    break;
                }

                builder.Append(c);
                index++;
            }

            if (inQuotes)
            {
                error = "Unterminated quote in response file '" + displayPath + "'.";
                return null;
            }

            tokens.Add(builder.ToString());
        }

        return tokens;
    }

    private static bool IsWhitespace(char value)
    {
        return value == ' ' || value == '\t' || value == '\r' || value == '\n';
    }
}
