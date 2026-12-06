# Configuration

Configuration is part of binding, not a separate layer: values are resolved into the command
instance by generated code.

## Precedence

```text
CLI > environment variable > JSON configuration > property initializer
```

Property initializers act as defaults, so a missing value never requires nullable handling in
the handler unless the type itself is nullable.

## Environment variables

- Explicit: `[Option(Env = "DEPLOY_ENV")]`.
- Convention: `APP_COMMAND_OPTION`, the upper snake case of the app, command path, and option
  name.
- Booleans accept `1/0`, `true/false`, `yes/no`, `on/off`.

## JSON configuration

```text
app deploy --config ./settings.json
app deploy           # RHL_CONFIG=./settings.json
```

- Keys are dot paths, for example `deploy.environment`.
- The default key shape is `command.path.option-name`; override with
  `[Option(Config = "section.key")]`.
- Arrays of scalars are supported.
- Implicit discovery of `appsettings.json` in the current directory and `~/.config/<app>/` is
  opt-in through `[assembly: RunesHelaConfigFile]`.

Implicit discovery stays off by default on purpose: probing for a file on every binding would
add I/O and allocations to the hot path.

## Secret redaction

`[Secret]` values never appear in:

- help output, including `--help --json`;
- the structured error envelope;
- configuration error messages, which never echo the offending value.

A malformed secret file therefore cannot leak through stderr or the JSON envelope.

## Configuration errors

| Code | Exit | When |
|---|---:|---|
| `RHL_CONFIG_NOT_FOUND` | 3 | `--config` or `RHL_CONFIG` points at a missing file |
| `RHL_CONFIG_INVALID` | 3 | Malformed JSON, non-object root, or non-scalar array |
| `RHL_CONFIG_INVALID_VALUE` | 3 | A value cannot be converted to the option type |

## Configuration schema

```text
app schema
app schema --config
```

`app schema` emits JSON Schema 2020-12 for the configuration surface, generated from the same
command model as help and MCP, so the schema cannot drift from the parser.

## Related

- [Commands and binding](commands-and-binding.md)
- [Artifacts](artifacts.md)
- [Error codes](../errors.md)
