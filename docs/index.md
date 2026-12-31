# RunesHela

**Treat the CLI as a compiler problem: one declaration, every artifact.**

RunesHela is a compile-time CLI framework for .NET. Declare commands as plain classes; the
compiler generates the parser, binder, router, help, shell completions, man pages, JSON Schema,
and MCP tools. Generated binding uses no reflection, the runtime has zero third-party
dependencies, and the hot path is allocation-free.

[![NuGet](https://img.shields.io/nuget/v/RunesHela.svg)](https://www.nuget.org/packages/RunesHela)
[![License](https://img.shields.io/badge/license-Apache--2.0-blue.svg)](https://github.com/karlmoriaty/RunesHela/blob/main/LICENSE)

**Status:** v1.9.0 published on GitHub Releases; v2.1.0 is the current version in `main`.

---

## Install

```text
dotnet add package RunesHela --version 1.0.1
```

Target framework: `net10.0` (C# 14).

## Hello, world

```csharp
using RunesHela;

return RunesHelaApp.Run(args);

/// <summary>
/// Greets a person.
/// </summary>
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

---

## Why RunesHela

- **One model, every artifact.** Help, `--help --json`, `describe`, `schema`, completion
  scripts, man pages, Markdown docs, and the MCP manifest all come from the same command model.
  They cannot drift.
- **Zero reflection, zero runtime dependencies.** The generator emits a parser and binder at
  compile time; generated code does not scan assemblies or invoke reflection.
- **Allocation-free hot path.** Parsing and binding five options performs no allocations beyond
  the command instance.
- **Native AOT first.** Generated apps publish with Native AOT, trimming, single-file, and
  ReadyToRun configurations; CI validates all of them.
- **Agent-native contract.** Protocol-negotiated MCP server with concurrent, cancellable tool
  calls, exposed resources, and one-command client install; non-TTY behavior, structured errors with next steps, destructive
  operation guards, stable exit codes, self-description, and a zero-dependency MCP stdio server.

---

## What gets generated

| Artifact | Command | Contents |
|---|---|---|
| Human help | `app --help`, `app <command> --help` | Usage, arguments, options, defaults, ENV, examples, exit codes |
| Machine help | `--help --json` | Stable JSON model for tools and agents |
| Full model | `app describe` | Every command, option, argument, default, ENV, config key, exit code |
| JSON Schema | `app schema` | Configuration schema (JSON Schema 2020-12) |
| Completions | `app completion bash\|zsh\|fish\|pwsh` | Static completion scripts; hidden `__complete` for dynamic candidates |
| Documentation | `app docs`, `app man` | Markdown and roff generated from the model |
| MCP | `app mcp --manifest`, `app mcp --stdio`, `app mcp --http`, `app mcp --install` | Tool manifest, JSON-RPC stdio and Streamable HTTP servers (negotiation, sessions, SSE streams, concurrent tools, cancellation, resources with subscriptions, prompts, server notifications and custom Log/Progress APIs), and client installation |

---

## Where to go next

| Page | Contents |
|---|---|
| [Quickstart](quickstart.md) | Create a project, declare a command, run it, publish it |
| [Commands and binding](guide/commands-and-binding.md) | Attributes, naming rules, syntax, types, validation, filters |
| [Configuration](guide/configuration.md) | Precedence, environment conventions, JSON files, secrets |
| [Artifacts](guide/artifacts.md) | Help, JSON model, schema, completions, man pages, MCP manifest |
| [MCP and agents](guide/mcp-and-agents.md) | Agent contract, stdio server, JSON-RPC shapes |
| [Structured output](guide/output.md) | Tables, records, JSON output, field projection, diagnostics |
| [Testing and templates](guide/testing.md) | `dotnet new runeshela-cli` template and `RunesHela.Testing` in-memory host |
| [Interactive prompts](guide/interactive.md) | `RunesHela.Prompts` terminal prompts with fail-fast non-interactive behavior |
| [Performance and Native AOT](guide/performance-and-aot.md) | Benchmarks, budgets, AOT size numbers |
| [Architecture](guide/architecture.md) | Design principles, generator pipeline, design documents |
| [Error codes](errors.md) | Runtime `RHL_*` codes, `RHLxxx` diagnostics, exit codes |
| [Migration](migration.md) | From System.CommandLine, Spectre.Console.Cli, ConsoleAppFramework, hand-written `Main` |

## Repository

- [Source code](https://github.com/karlmoriaty/RunesHela)
- [Changelog](https://github.com/karlmoriaty/RunesHela/blob/main/CHANGELOG.md)
- [Contributing](https://github.com/karlmoriaty/RunesHela/blob/main/CONTRIBUTING.md)
- [Chinese README](https://github.com/karlmoriaty/RunesHela/blob/main/README.zh-CN.md)

---

<p align="center">
  <img src="assets/karlmoriaty-logo-128.png" alt="karlmoriaty" width="64" height="64"><br>
  <sub>Built and maintained by <a href="https://github.com/karlmoriaty">karlmoriaty</a> · 3070687583@qq.com</sub>
</p>
