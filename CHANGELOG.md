# Changelog

All notable changes are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.1.0] - 2026-12-31

### Added

- Built-in structured output layer (`RunesHelaOutput`): `WriteTable`, `WriteRecord`,
  `WriteJson`, `WriteLine`, and `WriteVerbose`, plus `RunesHelaValue` typed cells and the
  fluent `RunesHelaJsonWriter`.
- Output formats: `text` (default), `plain`, `json`, `ndjson`, and `table`.
- New global options accepted before or after any command: `--format <FORMAT>`,
  `--fields <a,b>` (projection and ordering), `--no-header`, and `--pretty`; `-v` and
  `--quiet` are now handled consistently for verbose diagnostics.
- Aligned tables with right-aligned numeric columns and CJK-aware display width.
- Output options are surfaced in human help, `--help --json`, `describe`, generated Markdown
  docs, and bash/zsh/fish/PowerShell completions.
- New guide: `docs/guide/output.md`.

### Changed

- `--format` now also accepts `ndjson` and `table`; the unsupported-format hint lists all
  accepted values.

## [1.0.2] - 2026-12-31

### Changed

- Retired the Native AOT binary size target and failure threshold. Binary size is no
  longer a release gate; startup latency, allocation budgets, and feature breadth take
  priority. README, the performance guide, and the acceptance checklist were updated.

## [1.0.1] - 2026-12-07

### Fixed

- Exceptions thrown by asynchronous handlers are now mapped to exit code `1`
  with `RHL_INTERNAL_UNEXPECTED` instead of escaping as an unhandled exception.
  Regenerate the app to pick up the new guard; command-line syntax, exit codes
  for other paths, and the public API are unchanged.

## [1.0.0] - 2026-11-28

### Added

- Class-first commands: `[Command]` on POCOs with `[Option]` and `[Argument]`
  properties; no `partial`, interfaces, or base classes required.
- Compile-time generator: parser, binder, routing, help, completion, man pages,
  Markdown docs, JSON Schema, and MCP manifest from one model.
- CLI syntax: `--opt=value`, `--opt value`, `-o value`, negatable flags, repeated
  and comma-separated arrays, `--` terminator, negative positional numbers.
- Type conversion for primitives, enums, `Guid`, `DateTime(Offset)`, `TimeSpan`,
  `Uri`, `FileInfo`, `DirectoryInfo`, arrays, nullable values, and `IParsable<T>`.
- Binding precedence: CLI > environment > JSON configuration > property default.
- Environment conventions: `APP_COMMAND_OPTION` names and `1/0`, `true/false`,
  `yes/no`, `on/off` booleans.
- JSON configuration through the built-in parser (no reflection): `--config`,
  `RHL_CONFIG`, dot paths, scalar arrays, and opt-in implicit discovery with
  `[assembly: RunesHelaConfigFile]`.
- Configuration schema: `app schema` and `schema --config`.
- Validation attributes: `[Required]`, `[Range]`, `[Regex]`, `[Length]`.
- Structured errors with stable `RHL_*` codes, did-you-mean hints, `nextSteps`,
  and the 0/1/2/3/4/5/6/7/130/141 exit-code matrix.
- Agent contract: non-TTY behavior, destructive confirmation guard, `describe`,
  `schema`, completion scripts for bash/zsh/fish/pwsh, and `__complete`.
- MCP: `mcp --manifest` and `mcp --stdio` JSON-RPC server with tool annotations,
  destructive confirmation, and structured tool results.
- Filters: `[Command(Filters = ...)]` with declaration-order execution and
  `CommandContext`.
- Native AOT, trimmed single-file, and ReadyToRun validation in CI.
- Performance gates: zero-allocation binding, parse latency budgets, and
  generator no-op budgets.

### Known limitations

- Native AOT size delta is 432.7 KB, above the release target. Removing
  `System.Text.Json` cut it from 605.0 KB; the remaining gap requires a minimal
  profile planned for V1.1. See `docs/benchmarks/M8-benchmark-report.md`.
- MCP stdio processes requests sequentially and does not yet honor
  `notifications/cancelled`.
