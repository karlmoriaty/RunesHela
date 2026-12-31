using System.Globalization;
using System.Text;

namespace RunesHela.Prompts;

/// <summary>
/// Thrown when an interactive prompt cannot read a valid answer, including when standard input
/// is redirected.
/// </summary>
public sealed class RunesHelaPromptException : Exception
{
    /// <summary>Creates a prompt exception.</summary>
    /// <param name="message">The error message.</param>
    public RunesHelaPromptException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// Interactive prompts for terminal applications. Prompts write to the ambient console's error
/// stream and read from its input stream; when input is redirected they fail fast with
/// <see cref="RunesHelaPromptException"/> instead of hanging.
/// </summary>
public static class RunesHelaPrompts
{
    /// <summary>
    /// Gets a value indicating whether interactive input is available.
    /// </summary>
    public static bool IsInteractive
    {
        get
        {
            var interactive = RunesHelaConsole.Interactive;
            return interactive is not null && !interactive.IsInputRedirected;
        }
    }

    /// <summary>
    /// Asks a yes/no question.
    /// </summary>
    /// <param name="message">The question.</param>
    /// <param name="defaultValue">The answer used for an empty response.</param>
    /// <returns>The answer.</returns>
    public static bool Confirm(string message, bool defaultValue = false)
    {
        ArgumentNullException.ThrowIfNull(message);
        var console = RequireInteractive(message);
        var writer = console.Error;

        while (true)
        {
            writer.Write(message);
            writer.Write(defaultValue ? " [Y/n] " : " [y/N] ");
            writer.Flush();

            var line = ReadLine(console, message).Trim();

            if (line.Length == 0)
            {
                return defaultValue;
            }

            if (line.Equals("y", StringComparison.OrdinalIgnoreCase) ||
                line.Equals("yes", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (line.Equals("n", StringComparison.OrdinalIgnoreCase) ||
                line.Equals("no", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            writer.WriteLine("Please answer 'y' or 'n'.");
        }
    }

    /// <summary>
    /// Reads a line of text.
    /// </summary>
    /// <param name="message">The prompt message.</param>
    /// <param name="defaultValue">The value returned for an empty response, or <see langword="null"/> to require input.</param>
    /// <param name="secret">Whether to hide typed characters on a real terminal.</param>
    /// <returns>The entered value.</returns>
    public static string Text(string message, string? defaultValue = null, bool secret = false)
    {
        ArgumentNullException.ThrowIfNull(message);
        var console = RequireInteractive(message);
        var writer = console.Error;

        while (true)
        {
            writer.Write(message);

            if (!string.IsNullOrEmpty(defaultValue))
            {
                writer.Write(" [");
                writer.Write(defaultValue);
                writer.Write(']');
            }

            writer.Write(": ");
            writer.Flush();

            var line = secret ? ReadSecretLine(console, message) : ReadLine(console, message);

            if (line.Length == 0)
            {
                if (!string.IsNullOrEmpty(defaultValue))
                {
                    return defaultValue!;
                }

                writer.WriteLine("A value is required.");
                continue;
            }

            return line;
        }
    }

    /// <summary>
    /// Shows a numbered list and returns the selected zero-based index.
    /// </summary>
    /// <param name="message">The prompt message.</param>
    /// <param name="options">The options to display.</param>
    /// <param name="defaultIndex">The zero-based index returned for an empty response.</param>
    /// <returns>The selected zero-based index.</returns>
    public static int Select(string message, IReadOnlyList<string> options, int defaultIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(options);

        if (options.Count == 0)
        {
            throw new ArgumentException("At least one option is required.", nameof(options));
        }

        if (defaultIndex < 0 || defaultIndex >= options.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(defaultIndex));
        }

        var console = RequireInteractive(message);
        var writer = console.Error;

        writer.WriteLine(message);

        for (var i = 0; i < options.Count; i++)
        {
            writer.WriteLine("  " + (i + 1).ToString(CultureInfo.InvariantCulture) + ") " + options[i]);
        }

        while (true)
        {
            writer.Write("Select [1-" + options.Count.ToString(CultureInfo.InvariantCulture)
                + "] (default " + (defaultIndex + 1).ToString(CultureInfo.InvariantCulture) + "): ");
            writer.Flush();

            var line = ReadLine(console, message).Trim();

            if (line.Length == 0)
            {
                return defaultIndex;
            }

            if (int.TryParse(line, NumberStyles.None, CultureInfo.InvariantCulture, out var chosen) &&
                chosen >= 1 &&
                chosen <= options.Count)
            {
                return chosen - 1;
            }

            writer.WriteLine("Enter a number between 1 and " + options.Count.ToString(CultureInfo.InvariantCulture) + ".");
        }
    }

    /// <summary>
    /// Shows a numbered list and returns the selected zero-based indexes in ascending order.
    /// </summary>
    /// <param name="message">The prompt message.</param>
    /// <param name="options">The options to display.</param>
    /// <param name="defaults">Zero-based indexes returned for an empty response.</param>
    /// <returns>The selected zero-based indexes.</returns>
    public static IReadOnlyList<int> MultiSelect(
        string message,
        IReadOnlyList<string> options,
        IReadOnlyCollection<int>? defaults = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(options);

        if (options.Count == 0)
        {
            throw new ArgumentException("At least one option is required.", nameof(options));
        }

        var defaultSet = new SortedSet<int>();

        if (defaults is not null)
        {
            foreach (var index in defaults)
            {
                if (index < 0 || index >= options.Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(defaults));
                }

                defaultSet.Add(index);
            }
        }

        var console = RequireInteractive(message);
        var writer = console.Error;

        writer.WriteLine(message);

        for (var i = 0; i < options.Count; i++)
        {
            writer.WriteLine("  " + (i + 1).ToString(CultureInfo.InvariantCulture) + ") " + options[i]
                + (defaultSet.Contains(i) ? " [x]" : string.Empty));
        }

        while (true)
        {
            writer.Write("Select numbers separated by commas");

            if (defaultSet.Count > 0)
            {
                writer.Write(" (default ");
                writer.Write(string.Join(
                    ",",
                    defaultSet.Select(static index => (index + 1).ToString(CultureInfo.InvariantCulture))));
                writer.Write(')');
            }

            writer.Write(": ");
            writer.Flush();

            var line = ReadLine(console, message).Trim();

            if (line.Length == 0)
            {
                return defaultSet.ToArray();
            }

            var selected = new SortedSet<int>();
            var valid = true;

            foreach (var part in line.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ||
                    number < 1 ||
                    number > options.Count)
                {
                    valid = false;
                    break;
                }

                selected.Add(number - 1);
            }

            if (valid && selected.Count > 0)
            {
                return selected.ToArray();
            }

            writer.WriteLine("Enter numbers between 1 and "
                + options.Count.ToString(CultureInfo.InvariantCulture) + " separated by commas.");
        }
    }

    private static IInteractiveConsole RequireInteractive(string promptName)
    {
        var interactive = RunesHelaConsole.Interactive;

        if (interactive is null || interactive.IsInputRedirected)
        {
            throw new RunesHelaPromptException(
                "Interactive input is required for '" + promptName
                + "'. Run in an interactive terminal or pass the corresponding options instead.");
        }

        return interactive;
    }

    private static string ReadLine(IInteractiveConsole console, string promptName)
    {
        var line = console.In.ReadLine();

        if (line is null)
        {
            throw new RunesHelaPromptException(
                "Input ended before an answer was provided for '" + promptName + "'.");
        }

        return line;
    }

    private static string ReadSecretLine(IInteractiveConsole console, string promptName)
    {
        if (!ReferenceEquals(console.In, Console.In))
        {
            return ReadLine(console, promptName);
        }

        var builder = new StringBuilder();

        while (true)
        {
            var key = Console.ReadKey(intercept: true);

            if (key.Key == ConsoleKey.Enter)
            {
                console.Error.WriteLine();
                return builder.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (builder.Length > 0)
                {
                    builder.Length--;
                }

                continue;
            }

            if (key.Key == ConsoleKey.Escape)
            {
                throw new RunesHelaPromptException("Prompt '" + promptName + "' was cancelled.");
            }

            if (key.KeyChar != '\0')
            {
                builder.Append(key.KeyChar);
            }
        }
    }
}
