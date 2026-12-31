# Testing and templates

## Project template

Install the template package and create a ready-to-run CLI:

```text
dotnet new install RunesHela.Templates
dotnet new runeshela-cli -n MyCli
cd MyCli
dotnet run -- greet Ada --count 2 --loud
```

The template references the matching `RunesHela` package version (override with
`--RunesHelaVersion <version>` if needed) and enables XML documentation so examples from
`<example>` comments appear in `--help`. Every generated app already includes `describe`,
`schema`, completions, docs, man pages, and the MCP transports.

## Testing package

`RunesHela.Testing` runs the generated entry point in memory while capturing standard
output, standard error, and standard input:

```csharp
using RunesHela.Testing;

var result = await RunesHelaTestHost.RunAsync(new[] { "greet", "Ada", "--count", "2", "--loud" });

Assert.Equal(0, result.ExitCode);
Assert.Equal("HELLO, ADA!\nHELLO, ADA!\n", result.NormalizedStdout);
Assert.Equal(string.Empty, result.NormalizedStderr);
```

`RunesHelaTestResult` exposes `ExitCode`, `Stdout`, `Stderr`, `NormalizedStdout`, and
`NormalizedStderr` (CRLF normalized to LF).

### Options

```csharp
var result = await RunesHelaTestHost.RunAsync(
    new[] { "purge" },
    new RunesHelaTestOptions
    {
        Input = "y\n",
        InputRedirected = false,
    });
```

| Option | Default | Purpose |
|---|---|---|
| `Services` | `null` | `IServiceProvider` for constructor injection |
| `Input` | `null` | Text available to interactive prompts |
| `InputRedirected` | `true` | Set to `false` to simulate an interactive terminal |
| `Ansi` | `false` | Enable ANSI escape sequences on stderr |

`RunesHelaTestServices` is a minimal container for constructor injection:

```csharp
var services = new RunesHelaTestServices().Add<IGreeter>(new FakeGreeter());
var result = await RunesHelaTestHost.RunAsync(
    new[] { "di" },
    new RunesHelaTestOptions { Services = services });
```

`RunesHelaTestHost.Run(args, options)` is the synchronous counterpart. Runs are serialized
within the process because console streams are captured; avoid parallel test collections that
call the host concurrently.

## Related

- [Commands and binding](commands-and-binding.md)
- [Structured output](output.md)
- [Artifacts](artifacts.md)
