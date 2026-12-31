namespace RunesHela.Testing;

/// <summary>
/// Options controlling an in-memory <see cref="RunesHelaTestHost"/> run.
/// </summary>
public sealed class RunesHelaTestOptions
{
    /// <summary>Gets or initializes the service provider used for constructor injection.</summary>
    public IServiceProvider? Services { get; init; }

    /// <summary>Gets or initializes the standard input text available to interactive prompts.</summary>
    public string? Input { get; init; }

    /// <summary>
    /// Gets or initializes a value indicating whether standard input is redirected.
    /// Set to <see langword="false"/> together with <see cref="Input"/> to simulate an interactive terminal.
    /// </summary>
    public bool InputRedirected { get; init; } = true;

    /// <summary>Gets or initializes a value indicating whether ANSI escape sequences are supported on stderr.</summary>
    public bool Ansi { get; init; }
}

/// <summary>
/// The captured result of an in-memory command run.
/// </summary>
public sealed class RunesHelaTestResult
{
    /// <summary>Creates a result.</summary>
    /// <param name="exitCode">The process exit code.</param>
    /// <param name="stdout">The captured standard output.</param>
    /// <param name="stderr">The captured standard error.</param>
    public RunesHelaTestResult(int exitCode, string stdout, string stderr)
    {
        ExitCode = exitCode;
        Stdout = stdout;
        Stderr = stderr;
    }

    /// <summary>Gets the process exit code.</summary>
    public int ExitCode { get; }

    /// <summary>Gets the captured standard output.</summary>
    public string Stdout { get; }

    /// <summary>Gets the captured standard error.</summary>
    public string Stderr { get; }

    /// <summary>Gets standard output with <c>\r\n</c> normalized to <c>\n</c>.</summary>
    public string NormalizedStdout => Stdout.Replace("\r\n", "\n");

    /// <summary>Gets standard error with <c>\r\n</c> normalized to <c>\n</c>.</summary>
    public string NormalizedStderr => Stderr.Replace("\r\n", "\n");
}

/// <summary>
/// A minimal <see cref="IServiceProvider"/> for constructor injection in tests.
/// </summary>
public sealed class RunesHelaTestServices : IServiceProvider
{
    private readonly Dictionary<Type, object> _services = new();

    /// <summary>Registers a service instance keyed by <typeparamref name="TService"/>.</summary>
    /// <typeparam name="TService">The service type to register.</typeparam>
    /// <param name="instance">The service instance.</param>
    /// <returns>This container.</returns>
    public RunesHelaTestServices Add<TService>(TService instance)
        where TService : notnull
    {
        ArgumentNullException.ThrowIfNull(instance);
        _services[typeof(TService)] = instance;
        return this;
    }

    /// <summary>Resolves a registered service.</summary>
    /// <param name="serviceType">The service type.</param>
    /// <returns>The instance, or <see langword="null"/> when not registered.</returns>
    public object? GetService(Type serviceType)
    {
        return _services.TryGetValue(serviceType, out var value) ? value : null;
    }
}

/// <summary>
/// Runs generated RunesHela applications in memory with captured standard output, standard error,
/// and input. Runs are serialized within the process because standard console streams are captured.
/// </summary>
public static class RunesHelaTestHost
{
    private static readonly SemaphoreSlim s_gate = new(1, 1);

    /// <summary>Runs a generated application synchronously.</summary>
    /// <param name="args">Command-line arguments, excluding the executable name.</param>
    /// <param name="options">Optional test options.</param>
    /// <returns>The captured result.</returns>
    public static RunesHelaTestResult Run(string[] args, RunesHelaTestOptions? options = null)
    {
        return RunAsync(args, options).GetAwaiter().GetResult();
    }

    /// <summary>Runs a generated application asynchronously.</summary>
    /// <param name="args">Command-line arguments, excluding the executable name.</param>
    /// <param name="options">Optional test options.</param>
    /// <param name="cancellationToken">A token used to cancel the command.</param>
    /// <returns>The captured result.</returns>
    public static async Task<RunesHelaTestResult> RunAsync(
        string[] args,
        RunesHelaTestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(args);
        options ??= new RunesHelaTestOptions();

        await s_gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var output = new StringWriter();
            var error = new StringWriter();
            var console = new TestConsole(output, error, options.Input, options.InputRedirected, options.Ansi);
            var previousConsole = RunesHelaConsole.Current;
            var previousInteractive = RunesHelaConsole.Interactive;
            var previousOut = Console.Out;
            var previousError = Console.Error;

            RunesHelaConsole.Current = console;
            RunesHelaConsole.Interactive = console;
            Console.SetOut(output);
            Console.SetError(error);

            try
            {
                var exitCode = options.Services is null
                    ? await RunesHelaApp.RunAsync(args, cancellationToken).ConfigureAwait(false)
                    : await RunesHelaApp.RunAsync(args, options.Services, cancellationToken).ConfigureAwait(false);
                return new RunesHelaTestResult(exitCode, output.ToString(), error.ToString());
            }
            finally
            {
                Console.SetOut(previousOut);
                Console.SetError(previousError);
                RunesHelaConsole.Current = previousConsole;
                RunesHelaConsole.Interactive = previousInteractive;
            }
        }
        finally
        {
            s_gate.Release();
        }
    }

    private sealed class TestConsole : IInteractiveConsole
    {
        private readonly StringWriter _output;
        private readonly StringWriter _error;
        private readonly StringReader _input;

        public TestConsole(StringWriter output, StringWriter error, string? input, bool inputRedirected, bool ansi)
        {
            _output = output;
            _error = error;
            _input = new StringReader(input ?? string.Empty);
            IsInputRedirected = inputRedirected;
            IsAnsiSupported = ansi;
        }

        public TextWriter Out => _output;

        public TextWriter Error => _error;

        public TextReader In => _input;

        public bool IsOutputRedirected => true;

        public bool IsInputRedirected { get; }

        public bool IsAnsiSupported { get; }
    }
}
