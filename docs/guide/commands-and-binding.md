# Commands and binding

Everything here is declared on a plain class; the generator turns it into a parser, binder,
router, help text, and the rest of the artifacts.

## Attributes

| Attribute | Target | Purpose |
|---|---|---|
| `[Command("name")]` | class | Registers the class as a command; nested command classes become subcommands |
| `[Option]` | property | Declares an option, including short name, ENV variable, config key, and description |
| `[Argument(order)]` | property | Declares a positional argument |
| `[Required]`, `[Range]`, `[Regex]`, `[Length]` | property | Validation executed inside generated code |
| `[Secret]` | property | Redacts the value in every output path |
| `[assembly: RunesHelaConfigFile]` | assembly | Opts into implicit `appsettings.json` discovery |

`[Command]` also accepts `Description`, `Aliases`, `IsHidden`, `IsDestructive`, `IsIdempotent`,
and `Filters`.

## Naming rules

| Object | Default rule | Example | Override |
|---|---|---|---|
| Command name | Type name minus `Command`, kebab-case | `DeployCommand` → `deploy` | `[Command("deploy")]` |
| Nested path | Parent name + space + child name | `remote add` | `[Command("remote add")]` |
| Option name | Property name, kebab-case | `TimeoutSeconds` → `--timeout-seconds` | `[Option("timeout")]` |
| Short name | None (avoids collisions) | — | `[Option(Short = 't')]` |
| Position | `[Argument(order)]` | — | explicit order |
| Value name | Type name, upper case | `int` → `<INT>` | `ValueName` |

Option names are case-insensitive with an exact lowercase match preferred; command names are
case-sensitive, so routing stays deterministic.

## Accepted syntax

- `--opt=value`, `--opt value`
- `-o value`, `-o=value`
- Boolean flags, plus generated `--no-flag`
- `--` terminator
- Repeated options and comma-separated arrays
- Negative positional numbers

## Supported types

Primitives, enums, `Guid`, `DateTime(Offset)`, `TimeSpan`, `Uri`, `FileInfo`, `DirectoryInfo`,
arrays, nullable values, and `IParsable<T>`.

## Binding precedence

```text
CLI > environment variable > JSON configuration > property initializer
```

Environment variables come from `[Option(Env = "...")]` or the `APP_COMMAND_OPTION`
convention; booleans accept `1/0`, `true/false`, `yes/no`, `on/off`.

## Validation and secrets

- `[Required]`, `[Range]`, `[Regex]`, and `[Length]` are emitted into generated code, so
  validation costs no reflection.
- Failures surface as `RHL_USAGE_VALIDATION_FAILED` with exit code `2`.
- `[Secret]` values are redacted in help, errors, JSON envelopes, and configuration errors.

## Handlers

Any of these shapes work:

```csharp
public void Run();
public int Run();
public Task RunAsync();
public ValueTask<int> RunAsync();
```

Throw for unexpected failures: the framework maps them to exit code `1` with
`RHL_INTERNAL_UNEXPECTED`.

## Filters

`[Command(Filters = ...)]` declares filters that run in declaration order around the handler and
receive a `CommandContext`. Filters must be non-generic, non-abstract classes implementing
`RunesHela.IRunesHelaFilter` with an accessible parameterless constructor (`RHL037`–`RHL039`).

## Destructive commands

Set `IsDestructive = true` to require confirmation. When interactive input is unavailable and
`--yes` is missing, the command fails immediately with `RHL_USAGE_CONFIRMATION_REQUIRED` and
never hangs. A destructive command without a confirmation option also raises diagnostic `RHL008`.

## Reserved names

`describe`, `schema`, `mcp`, `completion`, `docs`, `man`, and `__complete` are reserved and
protected by diagnostic `RHL025`.

## Combined short options

Boolean short options can be combined, and a short option that takes a value consumes the
rest of its token or the next argument:

```text
app flags -ab                  # -a -b
app flags -abn Ada             # -a -b -n Ada
app flags -abnAda              # -a -b with -n = "Ada"
app flags -abn=Ada             # -a -b with -n = "Ada"
app flags -nAda                # -n = "Ada"
```

- Characters are processed left to right. A short option that takes a value consumes
  everything after it in the same token (an optional leading `=` is stripped) and stops the
  cluster; if nothing follows, it takes the next argument.
- Short flags may carry an inline boolean value as the last character, such as `-vb=true`.
- Unknown characters surface as individual short options and are reported by name.
- Negative numbers such as `-12`, the `--` terminator, and all previously supported forms
  (`-n`, `-n=5`, `-n5`) keep working.
- The generated binding passes the command's value-taking short option names to
  `CommandLineReader`, so clusters are resolved without allocations.

## Response files

Arguments starting with `@` are expanded from UTF-8 response files before parsing:

```text
app greet "Ada Lovelace" --count 2 --loud
app @args.txt
```

`args.txt` contains the same tokens separated by spaces, tabs, or newlines:

```text
greet "Ada Lovelace" --count 2
--loud
```

- Double quotes preserve whitespace; `\"` and `\\` escape a quote or backslash inside quotes.
  `""` produces an empty argument.
- Nested response files (`@inner.txt`) are expanded recursively and resolved relative to the
  containing file; top-level relative paths resolve against the current directory.
- `@@token` passes a literal argument starting with `@`; a bare `@` is passed through.
- Limits: nesting depth 8, 10,000 expanded arguments, 1 MiB per file. Circular references,
  missing or unreadable files, unterminated quotes, and limit violations fail with exit code
  `2` and `RHL_USAGE_RESPONSE_FILE`.
- A token such as `--option=@value` is not expanded; only whole tokens starting with `@` are.
- Expansion happens once at the CLI entry point (`RunesHelaApp.RunAsync`); MCP tool arguments
  are not expanded. `RunesHelaResponseFiles.TryExpand` exposes the same behavior for tests.

## Related

- [Configuration](configuration.md)
- [Artifacts](artifacts.md)
- [Error codes](../errors.md)
