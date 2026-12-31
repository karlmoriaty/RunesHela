# Artifacts

Every artifact is generated from one command model. Help, JSON, schema, completions, man pages,
docs, and the MCP manifest cannot disagree with the parser because they are projections of the
same data.

| Artifact | Command | Contents |
|---|---|---|
| Human help | `app --help`, `app <command> --help` | Usage, arguments, options, defaults, ENV, examples, exit codes |
| Machine help | `app --help --json` | Stable JSON model for tools and agents |
| Full model | `app describe` | Every command, option, argument, default, ENV, config key, exit code |
| JSON Schema | `app schema` | Configuration schema (JSON Schema 2020-12) |
| Completions | `app completion bash\|zsh\|fish\|pwsh` | Static completion scripts |
| Dynamic completion | `app __complete <words…>` | Hidden candidate provider used by the static scripts |
| Markdown docs | `app docs` | Command reference generated from the model |
| Man pages | `app man` | roff output generated from the model |
| MCP manifest | `app mcp --manifest` | Tool manifest derived from commands |
| MCP server | `app mcp --stdio`, `app mcp --http` | JSON-RPC 2.0 stdio and Streamable HTTP servers with tools, resources, and prompts |
| MCP install | `app mcp --install` | Writes or prints client configuration (`--client`, `--path`, `--print`) |

## Help

Human help is emitted as constant text, so writing it allocates nothing beyond the output
buffer. `--help --json` returns the same model in a stable, versioned JSON shape.

Document comments (`<summary>`, `<example>`) feed help only when
`<GenerateDocumentationFile>true</GenerateDocumentationFile>` is enabled; otherwise use
`[Command(Description = ...)]` and `[Option(Description = ...)]`.

## describe and schema

- `describe` is the complete machine-readable model: every command, option, argument, default,
  ENV variable, configuration key, and exit code. Agents use it to plan or repair invocations.
- `schema` produces JSON Schema 2020-12 for configuration files; `--config` narrows the output
  to a specific file's expectations.

## Completions

```text
app completion bash
app completion zsh
app completion fish
app completion pwsh
```

Scripts are static per shell. The hidden `__complete` command returns candidates at runtime for
position-dependent completion.

## Documentation output

```text
app docs
app man
```

Markdown and roff are generated from the model at runtime, so they always match the shipped
commands.

## Reserved names

`describe`, `schema`, `mcp`, `completion`, `docs`, `man`, and `__complete` cannot be used as
command names; violating this raises diagnostic `RHL025`.

## Related

- [MCP and agents](mcp-and-agents.md)
- [Commands and binding](commands-and-binding.md)
