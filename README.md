# RunesHela

**Treat the CLI as a compiler problem: one declaration, every artifact.**

RunesHela is a compile-time CLI framework for .NET. Declare commands as plain classes;
the compiler generates the parser, binder, router, help, shell completions, man pages,
JSON Schema, and MCP tools. Generated binding uses no reflection, the runtime has zero
third-party dependencies, and the hot path is allocation-free.

[![NuGet](https://img.shields.io/nuget/v/RunesHela.svg)](https://www.nuget.org/packages/RunesHela)
[![NuGet downloads](https://img.shields.io/nuget/dt/RunesHela.svg)](https://www.nuget.org/packages/RunesHela)
[![License](https://img.shields.io/badge/license-Apache--2.0-blue.svg)](LICENSE)

**Status:** v1.9.0 published on GitHub Releases; v2.1.0 is the current version in `main` (NuGet release pending trusted-publishing configuration).

[Quickstart](docs/quickstart.md) · [Documentation site](https://karlmoriaty.github.io/RunesHela/) · [Changelog](CHANGELOG.md) · [Documentation](#documentation) · [简体中文](README.zh-CN.md)

---

## Why RunesHela

- **One model, every artifact.** Help, `--help --json`, `describe`, `schema`,
  completion scripts, man pages, Markdown docs, and the MCP manifest all come from
  the same command model. They cannot drift.
- **Zero reflection, zero runtime dependencies.** The generator emits a parser and
  binder at compile time; generated code does not scan assemblies or invoke reflection.
- **Allocation-free hot path.** Parsing and binding five options performs no allocations
  beyond the command instance.
- **Native AOT first.** Generated apps publish with Native AOT, trimming, single-file,
  and ReadyToRun configurations; CI validates all of them.
- **Agent-native contract.** Non-TTY behavior, structured errors with next steps,
  destructive-operation guards, stable exit codes, self-description, and a zero-dependency
  MCP server with stdio and Streamable HTTP transports, protocol negotiation, concurrent
  cancellable tool calls, resources, prompts, and one-command client install.
- **Structured output built in.** Commands describe tables, records, or JSON once; `--format
  text|json|ndjson|table`, `--fields`, `--no-header`, and `--pretty` render it for humans,
  scripts, and agents without per-command formatting code.

---

## Install

```text
dotnet add package RunesHela --version 1.0.1
```

Target framework: `net10.0` (C# 14). The package includes the runtime, XML docs, and the
source generator under `analyzers/dotnet/cs`.

---

## Quickstart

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

Document comments (`<summary>` / `<example>`) require
`<GenerateDocumentationFile>true</GenerateDocumentationFile>`; otherwise use
`[Command(Description = ...)]` and `[Option(Description = ...)]`.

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
| MCP | `app mcp --manifest`, `app mcp --stdio`, `app mcp --http`, `app mcp --install` | Tool manifest with output schemas, concurrent JSON-RPC stdio and Streamable HTTP servers with resources, prompts, and cancellation, client configuration installer |

Reserved command names (`describe`, `schema`, `mcp`, `completion`, `docs`, `man`,
`__complete`) are protected by diagnostic `RHL025`.

---

## Binding, validation, and configuration

- **Syntax:** `--opt=value`, `--opt value`, `-o value`, `-o=value`, boolean flags,
  `--no-flag`, `--` terminator, repeated and comma-separated arrays, negative positional numbers,
  combined short flags (`-abc`), and attached short values (`-c5`, `-c=5`, `-abc5`).
- **Response files:** `@args.txt` expands UTF-8 token files (quotes, `\"`/`\\` escapes, nested
  files relative to the containing file, `@@` for a literal `@`); limits are depth 8, 10,000
  arguments, and 1 MiB per file, with `RHL_USAGE_RESPONSE_FILE` on failure.
- **Types:** primitives, enums, `Guid`, `DateTime(Offset)`, `TimeSpan`, `Uri`,
  `FileInfo`, `DirectoryInfo`, arrays, nullable values, and `IParsable<T>`.
- **Precedence:** CLI > environment > JSON configuration > property initializer.
- **Environment:** explicit `[Option(Env = "...")]` or the `APP_COMMAND_OPTION`
  convention; booleans accept `1/0`, `true/false`, `yes/no`, `on/off`.
- **Configuration:** `--config <PATH>` or `RHL_CONFIG`; dot-path keys
  (`deploy.environment`) with `[Option(Config = "...")]` overrides; opt-in implicit
  `appsettings.json` discovery via `[assembly: RunesHelaConfigFile]`.
- **Validation:** `[Required]`, `[Range]`, `[Regex]`, and `[Length]` execute inside
  generated code.
- **Errors:** stable `RHL_*` codes, did-you-mean hints, `nextSteps`, `docsUrl`, and the
  0/1/2/3/4/5/6/7/130/141 exit-code matrix. `[Secret]` values are redacted everywhere.

See [configuration and errors](docs/errors.md) for the full contract.

---

## Agent contract

- Non-TTY output never contains ANSI escapes; data goes to stdout and diagnostics to stderr.
- Destructive commands (`IsDestructive = true`) fail immediately without `--yes` when
  interactive input is unavailable; they never hang.
- `describe` and `--help --json` expose the complete model for generation and repair.
- `mcp --stdio` serves `initialize`, `tools/list`, `tools/call`, `resources/list`, and
  `resources/read` over JSON-RPC; tool results carry stdout/stderr, `isError`, and
  `structuredContent.exitCode`.
- Errors include actionable next steps, so an agent can retry without guessing.

---

## MCP

```text
app mcp --manifest                 # tool manifest with input/output schemas
app mcp --stdio                    # JSON-RPC 2.0 server over stdin/stdout
app mcp --http                     # Streamable HTTP server at http://127.0.0.1:3000/mcp
app mcp --http --host 0.0.0.0 --port 8080
app mcp --install                  # register in ./.mcp.json (Claude Code)
app mcp --install --http           # register the HTTP endpoint instead of stdio
app mcp --install --url https://example.com/mcp --print
app mcp --install --client cursor
app mcp --install --client codex   # ~/.codex/config.toml
app mcp --install --print          # print configuration without writing
```

- Negotiates MCP protocol versions `2025-06-18`, `2025-03-26`, and `2024-11-05`.
- stdio and Streamable HTTP transports: the HTTP endpoint supports sessions
  (`Mcp-Session-Id`), `DELETE` termination, `MCP-Protocol-Version` and `Origin`
  validation, chunked request bodies, JSON responses, and server-sent events
  (`GET /mcp` heartbeat streams plus SSE-encoded `POST` responses when preferred).
- Runs tool calls concurrently with isolated stdout/stderr capture; `notifications/cancelled`
  cancels in-flight calls through the handler's `CancellationToken`.
- Exposes `outputSchema` for every tool and generated artifacts as resources:
  `runeshela://describe`, `runeshela://docs`, `runeshela://schema`, `runeshela://help`.
- Exposes one prompt per visible command (`prompts/list`, `prompts/get`) with generated help
  text and an optional `request` argument.
- Server-initiated notifications: `logging/setLevel` + `notifications/message` logs
  (including custom `RunesHelaMcpNotifications.Log`), `_meta.progressToken` driven
  `notifications/progress` (including custom `ReportProgress`),
  `RunesHelaMcpNotifications.Notify*ListChanged()` broadcasts, and
  `resources/subscribe` / `NotifyResourceUpdated(uri)` updates over stdio or HTTP SSE streams.
- `--install` merges into existing JSON/TOML configurations for `claude-code`,
  `claude-desktop`, `cursor`, `vscode`, and `codex`; `--install --http` (or `--url`) writes a
  remote HTTP endpoint entry with `type: "http"` and `url`.

See the [MCP guide](docs/guide/mcp-and-agents.md).

---

## Structured output

Handlers describe data once and the framework renders it in the format the caller asked for:

```csharp
public int Run()
{
    RunesHelaOutput.WriteTable(
        new[] { "name", "count" },
        new[]
        {
            new RunesHelaValue[] { "alpha", 2 },
            new RunesHelaValue[] { "beta", 10 },
        });
    return 0;
}
```

```text
app report                                      # aligned table for humans
app report --format json                        # [{"name":"alpha","count":2},...]
app report --format ndjson                      # one object per line
app report --format table --no-header
app report --format json --fields count,name --pretty
```

- `RunesHelaOutput.WriteRecord(...)` renders a single record as `key: value` text, a JSON
  object, or a two-column table.
- `RunesHelaOutput.WriteJson(w => ...)` builds nested JSON with `RunesHelaJsonWriter`.
- `RunesHelaOutput.WriteVerbose(...)` writes to stderr only when `--verbose`/`-v` is set and
  `--quiet` is not.
- Global options are accepted before or after the command: `--format <text|plain|json|ndjson|table>`,
  `--fields <a,b>`, `--no-header`, `--pretty`, `--quiet`, `--verbose`.

See the [structured output guide](docs/guide/output.md).

---

## Testing and templates

```text
dotnet new install RunesHela.Templates
dotnet new runeshela-cli -n MyCli
```

Generated apps can be tested in memory with the `RunesHela.Testing` package:

```csharp
using RunesHela.Testing;

var result = await RunesHelaTestHost.RunAsync(new[] { "greet", "Ada", "--loud" });
Assert.Equal(0, result.ExitCode);
Assert.Equal("HELLO, ADA!\n", result.NormalizedStdout);
```

`RunesHelaTestOptions` supplies `Services`, `Input`, `InputRedirected`, and `Ansi`;
`RunesHelaTestServices` is a minimal DI container; `RunesHelaTestResult` exposes
`ExitCode`, `Stdout`, `Stderr`, and normalized variants.

See the [testing and templates guide](docs/guide/testing.md).

---

## Interactive prompts

The `RunesHela.Prompts` package adds terminal prompts that write to stderr and fail fast when
standard input is redirected:

```csharp
using RunesHela.Prompts;

var name = RunesHelaPrompts.Text("Name", "world");
var token = RunesHelaPrompts.Text("API token", secret: true);
var confirmed = RunesHelaPrompts.Confirm("Deploy?", defaultValue: false);
var target = RunesHelaPrompts.Select("Target", new[] { "staging", "production" });
var features = RunesHelaPrompts.MultiSelect("Features", new[] { "api", "web" }, new[] { 0 });
```

Check `RunesHelaPrompts.IsInteractive` before prompting; redirected input throws
`RunesHelaPromptException`. See the [interactive prompts guide](docs/guide/interactive.md).

---

## Performance and AOT

| Metric | Target | Current |
|---|---|---|
| Parsing + binding (5 options) | ≤ 1 µs, 0 B | budget enforced in CI; 0 B net allocation |
| Help / error allocation | 0 B / small | enforced by performance tests |
| Native AOT startup delta | ≤ 1 ms | 0.11 ms |

Native AOT binary size is not budgeted: features take priority over size. Trimming,
single-file, and ReadyToRun publishing remain supported and validated in CI, and the
runtime has no third-party dependencies.

---

## Compatibility

- Three-digit versions (`MAJOR.MINOR.PATCH`, decimal carry: `0.0.9` → `0.1.0`);
  small changes bump `PATCH`, large changes bump `MINOR`. The current version is `2.1.0`.
- Public API is tracked by `tests/RunesHela.Tests/PublicApiTests.approved.txt`; changes
  require an explicit baseline update.
- Generated JSON artifacts expose `schemaVersion`; additive fields are allowed in minor
  releases, removals require a major version.
- Exit codes and stdout/stderr separation are part of the compatibility contract.

See [CHANGELOG.md](CHANGELOG.md) and [release process](docs/release.md).

---

## Documentation

| Document | Contents |
|---|---|
| [Quickstart](docs/quickstart.md) | Install, declare commands, configuration, MCP, AOT |
| [Structured output](docs/guide/output.md) | `RunesHelaOutput`, formats, field projection, JSON writer |
| [Testing and templates](docs/guide/testing.md) | `dotnet new runeshela-cli`, `RunesHela.Testing` host and options |
| [Interactive prompts](docs/guide/interactive.md) | `RunesHela.Prompts` confirm, text, secret, select, and multi-select |
| [MCP and agents](docs/guide/mcp-and-agents.md) | Protocol negotiation, concurrent tools, cancellation, resources, client install |
| [Research and opportunity analysis](docs/00-research-and-opportunity.md) | Competitive landscape, market gap, positioning |
| [Product requirements](docs/01-product-requirements.md) | Goals, personas, requirements, non-functional targets |
| [Technical design](docs/02-technical-design.md) | Packages, compile-time model, generator pipeline, runtime, artifacts |
| [Implementation plan](docs/03-implementation-plan.md) | Milestones, task breakdown, dependencies |
| [Acceptance checklist](docs/04-acceptance-checklist.md) | Acceptance criteria and quality gates |
| [Architecture decisions](docs/05-architecture-decisions.md) | ADR-001 to ADR-016 |
| [Decision log](docs/06-decisions.md) | Closed naming, licensing, and scope decisions |
| [Migration guide](docs/migration.md) | From System.CommandLine, Spectre.Console.Cli, ConsoleAppFramework, hand-written `Main` |
| [Error codes](docs/errors.md) | Runtime `RHL_*` codes, `RHLxxx` diagnostics, exit codes |
| [Release process](docs/release.md) | Versioning, trusted publishing, rollback, supply chain |
| [Benchmarks](docs/benchmarks/M8-benchmark-report.md) | M0–M8 performance, AOT, packaging reports |
| [Chinese README](README.zh-CN.md) | 中文说明（副文档） |

---

## Build from source

```text
dotnet restore RunesHela.slnx
dotnet build RunesHela.slnx -c Release -m:1
dotnet test tests/RunesHela.Tests -c Release
dotnet test tests/RunesHela.Generator.Tests -c Release
dotnet test tests/RunesHela.Integration.Tests -c Release
dotnet test tests/RunesHela.Performance.Tests -c Release
```

Pack the NuGet package (runtime + analyzer + symbols):

```text
dotnet pack src/RunesHela/RunesHela.csproj -c Release -o artifacts/packages
```

---

## Contributing, security, and license

- [Contributing](CONTRIBUTING.md) — build, test, DCO sign-off (`git commit -s`), and PR checks.
- [Security policy](SECURITY.md) — private vulnerability reporting and disclosure timeline.
- [Apache-2.0](LICENSE) — see also [NOTICE](NOTICE).

RunesHela is not affiliated with any other CLI framework. The runtime depends only on
the BCL.

---

<p align="center">
  <img src="https://raw.githubusercontent.com/karlmoriaty/RunesHela/main/docs/assets/karlmoriaty-logo-128.png" alt="karlmoriaty" width="72" height="72"><br>
  <sub>Built and maintained by <a href="https://github.com/karlmoriaty">karlmoriaty</a> · 3070687583@qq.com</sub>
</p>

