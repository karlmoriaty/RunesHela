using RunesHela;

[assembly: RunesHelaConfigFile]

namespace RunesHela.Integration.Tests;

public enum Mode
{
    Fast,
    Safe,
}

public interface IGreeter
{
    string Greet(string name);
}

public static class FilterLog
{
    private static readonly List<string> s_entries = new();

    public static IReadOnlyList<string> Entries => s_entries;

    public static void Add(string entry)
    {
        s_entries.Add(entry);
    }

    public static void Clear()
    {
        s_entries.Clear();
    }
}

public sealed class OuterFilter : IRunesHelaFilter
{
    public async ValueTask<int> InvokeAsync(CommandContext context, Func<CommandContext, ValueTask<int>> next)
    {
        FilterLog.Add("outer:before:" + context.CommandPath);
        var result = await next(context).ConfigureAwait(false);
        FilterLog.Add("outer:after:" + context.CommandPath);
        return result;
    }
}

public sealed class InnerFilter : IRunesHelaFilter
{
    public async ValueTask<int> InvokeAsync(CommandContext context, Func<CommandContext, ValueTask<int>> next)
    {
        FilterLog.Add("inner:before:" + context.CommandPath);
        var result = await next(context).ConfigureAwait(false);
        FilterLog.Add("inner:after:" + context.CommandPath);
        return result;
    }
}

/// <summary>
/// Greets a person.
/// </summary>
/// <example>greet Ada --count 2 --loud</example>
[Command("greet", Aliases = new[] { "hi" }, Description = "Greets a person.")]
public sealed class GreetCommand
{
    /// <summary>
    /// Person to greet.
    /// </summary>
    [Argument(0, Description = "Person to greet.")]
    public string Name { get; init; } = "world";

    /// <summary>
    /// Number of greetings.
    /// </summary>
    [Option(Short = 'c', Description = "Number of greetings.", Env = "RHL_GREET_COUNT")]
    [Range(1, 5)]
    public int Count { get; init; } = 1;

    /// <summary>
    /// Uppercase the greeting.
    /// </summary>
    [Option(Description = "Uppercase the greeting.")]
    public bool Loud { get; init; }

    /// <summary>
    /// Greeting mode.
    /// </summary>
    [Option(Description = "Greeting mode.")]
    public Mode Mode { get; init; } = Mode.Fast;

    /// <summary>
    /// Tags to print.
    /// </summary>
    [Option(Short = 't', Description = "Tags to print.")]
    public string[] Tags { get; init; } = Array.Empty<string>();

    /// <summary>
    /// API token.
    /// </summary>
    [Option(Description = "API token.", Env = "RHL_TOKEN")]
    [Secret]
    public string? Token { get; init; }

    /// <summary>
    /// Secret numeric code.
    /// </summary>
    [Option(Description = "Secret numeric code.")]
    [Secret]
    public int? Pin { get; init; }

    public void Run()
    {
        var text = "Hello, " + Name + "!";

        if (Loud)
        {
            text = text.ToUpperInvariant();
        }

        for (var i = 0; i < Count; i++)
        {
            Console.WriteLine(text);
        }

        if (Mode == Mode.Safe)
        {
            Console.WriteLine("mode=safe");
        }

        if (Tags.Length > 0)
        {
            Console.WriteLine("tags=" + string.Join(",", Tags));
        }

        if (Token is not null)
        {
            Console.WriteLine("token-length=" + Token.Length);
        }
    }
}

[Command("deploy", Description = "Deploys a target.")]
public sealed class DeployCommand
{
    /// <summary>
    /// Deployment target.
    /// </summary>
    [Argument(0, Description = "Deployment target.")]
    public string Target { get; init; } = "all";

    /// <summary>
    /// Target environment.
    /// </summary>
    [Option(Short = 'e', Description = "Target environment.")]
    public string Environment { get; init; }

    public int Run()
    {
        Console.WriteLine("deploy " + Target + " -> " + Environment);
        return 0;
    }
}

[Command("copy", Description = "Copies a file.")]
public sealed class CopyCommand
{
    /// <summary>
    /// Source path.
    /// </summary>
    [Argument(0, Description = "Source path.")]
    public string Source { get; init; }

    /// <summary>
    /// Destination path.
    /// </summary>
    [Argument(1, Description = "Destination path.")]
    public string Destination { get; init; }

    public int Run()
    {
        Console.WriteLine("copy " + Source + " -> " + Destination);
        return 0;
    }
}

[Command("sum", Description = "Sums numbers.")]
public sealed class SumCommand
{
    /// <summary>
    /// Numbers to sum.
    /// </summary>
    [Argument(0, Description = "Numbers to sum.")]
    public int[] Numbers { get; init; } = Array.Empty<int>();

    public int Run()
    {
        Console.WriteLine("sum=" + Numbers.Sum());
        return 0;
    }
}

[Command("parent", Description = "Parent command.")]
public sealed class ParentCommand
{
    [Command("child", Description = "Child command.")]
    public sealed class ChildCommand
    {
        /// <summary>
        /// Leaf command.
        /// </summary>
        /// <example>parent child leaf --value 3</example>
        [Command("leaf", Description = "Leaf command.")]
        public sealed class LeafCommand
        {
            /// <summary>
            /// Value to echo.
            /// </summary>
            [Option(Description = "Value to echo.")]
            public int Value { get; init; } = 7;

            public int Run()
            {
                Console.WriteLine("leaf=" + Value);
                return 0;
            }
        }
    }
}

[Command("fail", Description = "Returns a custom exit code.")]
public sealed class FailCommand
{
    public int Run()
    {
        return 7;
    }
}

[Command("count", Description = "Counts asynchronously.")]
public sealed class CountCommand
{
    public async ValueTask<int> RunAsync()
    {
        await Task.Yield();
        Console.WriteLine("counted");
        return 4;
    }
}

[Command("pending", Description = "Declares no handler.")]
public sealed class PendingCommand
{
}

[Command("di", Description = "Uses constructor injection.")]
public sealed class DiCommand
{
    private readonly IGreeter _greeter;

    public DiCommand(IGreeter greeter)
    {
        _greeter = greeter;
    }

    public void Run()
    {
        Console.WriteLine(_greeter.Greet("di"));
    }
}

[Command("purge", Description = "Deletes everything.", IsDestructive = true)]
public sealed class PurgeCommand
{
    [Argument(0, Description = "Target to purge.")]
    public string Target { get; init; } = "all";

    public int Run()
    {
        Console.WriteLine("purged " + Target);
        return 0;
    }
}

[Command("boom", Description = "Throws an exception.")]
public sealed class BoomCommand
{
    public int Run()
    {
        throw new InvalidOperationException("boom");
    }
}

[Command("boom-async", Description = "Throws from an asynchronous handler.")]
public sealed class BoomAsyncCommand
{
    public async Task RunAsync()
    {
        await Task.Yield();
        throw new InvalidOperationException("async-boom");
    }
}

[Command(
    "filtered",
    Description = "Runs through filters.",
    Filters = new[] { nameof(OuterFilter), nameof(InnerFilter) })]
public sealed class FilteredCommand
{
    public int Run()
    {
        FilterLog.Add("handler");
        return 5;
    }
}

[Command("report", Description = "Writes a table.")]
public sealed class ReportCommand
{
    public void Run()
    {
        RunesHelaOutput.WriteTable(
            new[] { "name", "count" },
            new[]
            {
                new RunesHelaValue[] { "alpha", 2 },
                new RunesHelaValue[] { "b", 10 },
            });
    }
}

[Command("status", Description = "Writes a record.")]
public sealed class StatusCommand
{
    public void Run()
    {
        RunesHelaOutput.WriteRecord(
            ("name", "Ada"),
            ("count", 2),
            ("ok", true),
            ("missing", RunesHelaValue.Null));
    }
}

[Command("nested", Description = "Writes a nested JSON document.")]
public sealed class NestedCommand
{
    public void Run()
    {
        RunesHelaOutput.WriteJson(writer =>
        {
            writer.StartObject()
                .Name("ok").Value(true)
                .Name("items").StartArray().Value(1).Value(2).EndArray()
                .EndObject();
        });
    }
}

[Command("notify", Description = "Broadcasts MCP list-changed notifications.")]
public sealed class NotifyCommand
{
    public void Run()
    {
        RunesHelaMcpNotifications.NotifyToolsListChanged();
        RunesHelaMcpNotifications.NotifyResourcesListChanged();
        RunesHelaMcpNotifications.NotifyPromptsListChanged();
        RunesHelaMcpNotifications.NotifyResourceUpdated("runeshela://describe");
        RunesHelaMcpNotifications.NotifyResourceUpdated("runeshela://docs");
    }
}

[Command("log", Description = "Writes custom MCP logs.")]
public sealed class LogCommand
{
    public void Run()
    {
        RunesHelaMcpNotifications.Log("info", "custom info log");
        RunesHelaMcpNotifications.Log("debug", "custom debug log");
        RunesHelaMcpNotifications.Log("warning", "custom-logger", "custom warning log");
    }
}

[Command("progress", Description = "Reports custom MCP progress.")]
public sealed class ProgressCommand
{
    public void Run()
    {
        RunesHelaMcpNotifications.ReportProgress(1, 3, "step 1");
        RunesHelaMcpNotifications.ReportProgress(2, 3, "step 2");
        RunesHelaMcpNotifications.ReportProgress(3, 3);
    }
}

[Command("flags", Description = "Tests combined short options.")]
public sealed class FlagsCommand
{
    [Option(Short = 'a', Description = "Alpha flag.")]
    public bool Alpha { get; init; }

    [Option(Short = 'b', Description = "Beta flag.")]
    public bool Beta { get; init; }

    [Option(Short = 'n', Description = "Name value.")]
    public string Name { get; init; } = "x";

    public void Run()
    {
        Console.WriteLine("a=" + Alpha + ";b=" + Beta + ";n=" + Name);
    }
}

[Command("traced", Description = "Writes a verbose diagnostic.")]
public sealed class TracedCommand
{
    public void Run()
    {
        RunesHelaOutput.WriteVerbose("trace: step");
        RunesHelaOutput.WriteLine("done");
    }
}

public static class SlowState
{
    public static volatile bool Started;
    public static volatile bool Canceled;
}

[Command("slow", Description = "Waits until cancelled.")]
public sealed class SlowCommand
{
    private readonly CancellationToken _cancellationToken;

    public SlowCommand(CancellationToken cancellationToken)
    {
        _cancellationToken = cancellationToken;
    }

    public async Task<int> RunAsync()
    {
        SlowState.Started = true;

        try
        {
            await Task.Delay(Timeout.Infinite, _cancellationToken);
        }
        catch (OperationCanceledException)
        {
            SlowState.Canceled = true;
            throw;
        }

        return 0;
    }
}

public static class ParallelState
{
    public static int Active;
    public static int MaxActive;

    public static void Reset()
    {
        Active = 0;
        MaxActive = 0;
    }
}

[Command("parallel", Description = "Writes a value concurrently.")]
public sealed class ParallelCommand
{
    [Option(Description = "Value to write.")]
    public string Value { get; init; } = "x";

    public async Task<int> RunAsync()
    {
        var active = Interlocked.Increment(ref ParallelState.Active);

        if (active > ParallelState.MaxActive)
        {
            ParallelState.MaxActive = active;
        }

        try
        {
            for (var i = 0; i < 50 && ParallelState.Active < 2; i++)
            {
                await Task.Delay(10);
            }

            Console.WriteLine("begin=" + Value);
            await Task.Delay(20);
            Console.WriteLine("end=" + Value);
            return 0;
        }
        finally
        {
            Interlocked.Decrement(ref ParallelState.Active);
        }
    }
}
