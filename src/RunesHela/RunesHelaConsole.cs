namespace RunesHela;

/// <summary>
/// Abstraction over standard output, standard error, and terminal capability detection.
/// </summary>
public interface IConsole
{
    /// <summary>
    /// Gets the writer used for command data.
    /// </summary>
    TextWriter Out { get; }

    /// <summary>
    /// Gets the writer used for diagnostics, errors, and progress.
    /// </summary>
    TextWriter Error { get; }

    /// <summary>
    /// Gets a value indicating whether standard output is redirected.
    /// </summary>
    bool IsOutputRedirected { get; }

    /// <summary>
    /// Gets a value indicating whether ANSI escape sequences may be written to the error stream.
    /// </summary>
    bool IsAnsiSupported => false;
}

/// <summary>
/// Adds interactive input capabilities for confirmation prompts.
/// </summary>
public interface IInteractiveConsole : IConsole
{
    /// <summary>
    /// Gets a value indicating whether standard input is redirected.
    /// </summary>
    bool IsInputRedirected { get; }

    /// <summary>
    /// Gets the reader used for interactive prompts.
    /// </summary>
    TextReader In { get; }
}

/// <summary>
/// Provides the ambient console used by generated command entry points.
/// </summary>
public static class RunesHelaConsole
{
    private static readonly AsyncLocal<IConsole?> s_karl0 = new();
    private static readonly AsyncLocal<IInteractiveConsole?> s_karl1 = new();

    /// <summary>
    /// Gets or sets the console used by the runtime. Intended for tests and hosts.
    /// The value is scoped to the current asynchronous flow so concurrent command invocations stay isolated.
    /// </summary>
    public static IConsole Current
    {
        get => s_karl0.Value ?? SystemConsole.Instance;
        set => s_karl0.Value = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Gets or sets the console used for interactive confirmation prompts.
    /// </summary>
    public static IInteractiveConsole? Interactive
    {
        get
        {
            var interactive = s_karl1.Value;

            if (interactive is null)
            {
                interactive = SystemInteractiveConsole.Instance;
                s_karl1.Value = interactive;
            }

            return interactive;
        }
        set => s_karl1.Value = value;
    }

    private sealed class SystemConsole : IConsole
    {
        public static readonly SystemConsole Instance = new();

        public TextWriter Out => Console.Out;

        public TextWriter Error => Console.Error;

        public bool IsOutputRedirected => Console.IsOutputRedirected;

        public bool IsAnsiSupported { get; } = MoriatyDetectAnsiSupport();

        private static bool MoriatyDetectAnsiSupport()
        {
            if (Console.IsErrorRedirected)
            {
                return false;
            }

            if (Environment.GetEnvironmentVariable("NO_COLOR") is not null)
            {
                return false;
            }

            return !string.Equals(
                Environment.GetEnvironmentVariable("TERM"),
                "dumb",
                StringComparison.OrdinalIgnoreCase);
        }
    }

    private sealed class SystemInteractiveConsole : IInteractiveConsole
    {
        public static readonly SystemInteractiveConsole Instance = new();

        public TextWriter Out => Console.Out;

        public TextWriter Error => Console.Error;

        public bool IsOutputRedirected => Console.IsOutputRedirected;

        public bool IsAnsiSupported => SystemConsole.Instance.IsAnsiSupported;

        public bool IsInputRedirected => Console.IsInputRedirected;

        public TextReader In => Console.In;
    }
}
