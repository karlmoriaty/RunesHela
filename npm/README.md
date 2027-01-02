# RunesHela

**Treat the CLI as a compiler problem: one declaration, every artifact.**

RunesHela is a compile-time CLI framework for .NET. Declare commands as plain classes;
the compiler generates the parser, binder, router, help, shell completions, man pages,
JSON Schema, and MCP tools. Generated binding uses no reflection, the runtime has zero
third-party dependencies, and the hot path is allocation-free.

This npm package is the official npm entry point and quickstart helper for RunesHela.
The framework itself is distributed via NuGet:

```text
dotnet add package RunesHela
```

## Quickstart

```text
npx runeshela
```

The helper prints the install command, documentation links, and package version.
You can also check the version with `npx runeshela --version`.

## Why RunesHela

- **One model, every artifact.** Help, `--help --json`, `describe`, `schema`, completion
  scripts, man pages, Markdown docs, and the MCP manifest all come from the same command
  model. They cannot drift.
- **Zero reflection, zero runtime dependencies.** The generator emits a parser and binder
  at compile time; generated code does not scan assemblies or invoke reflection.
- **Allocation-free hot path.** Parsing and binding five options performs no allocations
  beyond the command instance.
- **Native AOT first.** Generated apps publish with Native AOT, trimming, single-file,
  and ReadyToRun configurations; CI validates all of them.
- **Agent-native contract.** Non-TTY behavior, structured errors with next steps,
  destructive-operation guards, stable exit codes, self-description, and a zero-dependency
  MCP server with stdio and Streamable HTTP transports, protocol negotiation, concurrent
  cancellable tool calls, resources, prompts, and one-command client install.
- **Structured output built in.** Commands describe tables, records, or JSON once;
  `--format text|json|ndjson|table`, `--fields`, `--no-header`, and `--pretty` render it
  for humans, scripts, and agents without per-command formatting code.

## Hello, world

```csharp
using RunesHela;

return RunesHelaApp.Run(args);

/// <summary>Greets a person.</summary>
/// <example>greet Ada --count 2</example>
[Command("greet", Description = "Greets a person.")]
public sealed class GreetCommand
{
    /// <summary>Person to greet.</summary>
    [Argument(0, Description = "Person to greet.")]
    public string Name { get; init; } = "world";

    /// <summary>Repeat count.</summary>
    [Option(Short = 'c', Description = "Repeat count.", Env = "APP_COUNT")]
    [Range(1, 5)]
    public int Count { get; init; } = 1;

    public int Run()
    {
        for (var i = 0; i < Count; i++)
        {
            Console.WriteLine("Hello, " + Name + "!");
        }

        return 0;
    }
}
```

No `partial`, interface, base class, or manual parser is required.

```text
app greet Ada --count 2
app greet --help
app greet --help --json
app describe
app schema
app mcp --manifest
```

## MCP and agents

Generated apps can serve their commands as MCP tools:

```text
app mcp --manifest
app mcp --stdio
app mcp --http
app mcp --install
```

The MCP surface covers tools, resources, prompts, subscriptions, notifications, and
client installation, all derived from the same command declarations.

## Documentation

- [Documentation site](https://karlmoriaty.github.io/RunesHela/)
- [Quickstart](https://github.com/karlmoriaty/RunesHela/blob/main/docs/quickstart.md)
- [MCP and agents](https://github.com/karlmoriaty/RunesHela/blob/main/docs/guide/mcp-and-agents.md)
- [Changelog](https://github.com/karlmoriaty/RunesHela/blob/main/CHANGELOG.md)
- [简体中文](https://github.com/karlmoriaty/RunesHela/blob/main/README.zh-CN.md)

## Links

- Repository: <https://github.com/karlmoriaty/RunesHela>
- NuGet: <https://www.nuget.org/packages/RunesHela>
- Issues: <https://github.com/karlmoriaty/RunesHela/issues>

## License

Apache-2.0
