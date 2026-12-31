# Changelog

All notable changes are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.1.0] - 2026-12-31

### Added

- Combined short options: boolean short flags combine (`-abc`), a short value option at the
  end of a cluster consumes the next argument (`-abn Ada`), and attached values are accepted
  (`-abnAda`, `-abn=Ada`, `-cn5`, `-n=5`). A value option in the middle of a cluster consumes
  the remaining characters as its value. Negative numbers, `--`, and existing single-option
  forms are preserved; short flags can carry an inline boolean as the final character
  (`-ab=true`).
- `CommandLineReader(ReadOnlySpan<string> args, ReadOnlySpan<char> valueShortNames)` lets the
  generated binding declare value-taking short option names for allocation-free clusters.
- `RunesHela.Prompts` package: `RunesHelaPrompts.Confirm`, `Text` (with `secret`),
  `Select`, `MultiSelect`, and `IsInteractive`. Prompts write to stderr, re-prompt on invalid
  answers, and fail fast with `RunesHelaPromptException` when input is redirected or ends.
- Documentation: interactive prompts guide, combined short options section, README/zh-CN
  updates, release process notes for four packages.

### Changed

- Package versions advanced to 2.1.0, including `RunesHela.Testing`,
  `RunesHela.Templates` (template references `RunesHela` 2.1.0), and the new
  `RunesHela.Prompts` package. CI packs and verifies all four packages.

## [2.0.0] - 2026-12-31

### Added

- `RunesHela.Testing` package: in-memory `RunesHelaTestHost` (`Run` / `RunAsync`) with
  `RunesHelaTestOptions` (`Services`, `Input`, `InputRedirected`, `Ansi`),
  `RunesHelaTestServices`, and `RunesHelaTestResult` (`ExitCode`, `Stdout`, `Stderr`,
  `NormalizedStdout`, `NormalizedStderr`). Runs are serialized and restore console state.
- `RunesHela.Templates` package with `dotnet new runeshela-cli`: a minimal greet project
  referencing the matching RunesHela package version (overridable with `--RunesHelaVersion`),
  with XML docs and examples enabled.
- CI packs and verifies all three packages and runs a template smoke test; the release
  workflow packs all three packages.
- Documentation: `docs/guide/testing.md`, README testing/template sections, quickstart
  template instructions, and release process notes.

### Changed

- Package version advanced to 2.0.0 following decimal-carry versioning after 1.9.0.

## [1.9.0] - 2026-12-31

### Added

- Response files: arguments starting with `@` are expanded from UTF-8 files before parsing,
  with whitespace separation, double quoting, `\"`/`\\` escapes inside quotes, and `""` for
  an empty argument. `@@token` passes a literal leading `@`; a bare `@` is passed through.
- Nested response files expand recursively relative to the containing file; top-level
  relative paths resolve against the current directory.
- Security limits: nesting depth 8, 10,000 expanded arguments, and 1 MiB per file. Missing,
  unreadable, circular, malformed, or oversized files fail with exit code `2` and the new
  `RHL_USAGE_RESPONSE_FILE` error code (text and JSON envelopes).
- `RunesHelaResponseFiles.TryExpand(args, out expanded, out error)` public API; the hot path
  returns the original array unchanged when no response-file tokens are present.
- Generated entry points expand response files before dispatch; MCP tool arguments are not
  expanded.
- Unit and integration tests for quoting, escapes, nesting, cycles, depth/argument limits,
  literal `@`, missing files, and structured errors.

## [1.8.0] - 2026-12-31

### Added

- Resource subscriptions: `resources/subscribe` and `resources/unsubscribe` for known
  resource URIs (unknown URIs return `-32002`, missing URI `-32602`), with the
  `resources` capability now advertising `subscribe: true`.
- `RunesHelaMcpNotifications.NotifyResourceUpdated(uri)` broadcasts
  `notifications/resources/updated` only to subscribed clients (stdio connection or HTTP
  SSE streams of sessions subscribed to that URI). Subscriptions are removed when an HTTP
  session is deleted.
- Custom log API: `RunesHelaMcpNotifications.Log(level, message)`,
  `Log(level, logger, message)`, and `IsLogEnabled(level)`. Handler logs respect the active
  session's `logging/setLevel` and are ignored outside MCP tool calls.
- Custom progress API: `RunesHelaMcpNotifications.ReportProgress(progress, total, message?)`.
  Notifications are emitted only when `_meta.progressToken` is present; custom reporting
  suppresses the automatic completion progress notification while the automatic start
  remains. `progress` must be non-negative and `total` positive.
- Ambient MCP notification context scoped per tool call over async flow, shared by stdio
  and Streamable HTTP execution.
- Integration tests for stdio and HTTP subscriptions, custom logs with filtering and logger
  names, and custom progress sequences.

## [1.7.0] - 2026-12-31

### Added

- `mcp --install --http` writes Streamable HTTP client configurations instead of stdio
  commands. The default endpoint is `http://127.0.0.1:3000/mcp`, derived from `--host` and
  `--port` (wildcard hosts normalize to loopback).
- New `mcp --url <URL>` option overrides the HTTP endpoint and implies `--install`; only
  absolute `http`/`https` URLs are accepted (`RHL_USAGE_INVALID_VALUE` otherwise).
- Per-client HTTP entries: `type: "http"` + `url` for `claude-code`, `claude-desktop`, and
  `vscode` (`servers` key); `url` only for `cursor`; `[mcp_servers."<name>"]` with `url` for
  `codex`. Existing JSON/TOML files are merged as before.
- `RunesHelaMcpInstaller.Install` overload accepting HTTP mode, URL, host, and port (the
  existing five-parameter overload remains for compatibility).
- `mcp --help` documents `--url` and the HTTP install form; `--http` can now be combined with
  `--install`.
- Integration tests for HTTP install output across all clients, URL validation, and JSON/TOML
  merging.

## [1.6.0] - 2026-12-31

### Added

- Server-initiated MCP notifications on both stdio and Streamable HTTP:
  - Logging: `logging/setLevel` validates RFC 5424 levels (`emergency` through `debug`)
    and stores the level per HTTP session (process-wide for stdio); tool calls emit
    `notifications/message` (`info` on start, `info` on success or `error` on non-zero
    exit) when the configured level allows it. Logging stays off until a level is set.
  - Progress: `tools/call` requests with `_meta.progressToken` receive
    `notifications/progress` messages for start (`progress: 0`, `total: 1`) and completion
    (`progress: 1`, `total: 1`).
  - List changed: new `RunesHelaMcpNotifications` API with
    `NotifyToolsListChanged()`, `NotifyResourcesListChanged()`, and
    `NotifyPromptsListChanged()`; notifications are written to stdio or broadcast to all
    open HTTP SSE streams.
- Capabilities now advertise `listChanged: true` for tools, resources, and prompts, plus
  `logging: {}`.
- HTTP SSE connections are serialized through a dedicated writer so broadcast
  notifications, heartbeat comments, and responses never interleave; `POST` SSE tool calls
  register as notification targets for their session.
- Integration tests for logging levels, progress tokens, and list-changed broadcasts over
  stdio and HTTP SSE.

## [1.5.0] - 2026-12-31

### Added

- Streamable HTTP server-sent events:
  - `GET /mcp` with `Accept: text/event-stream` opens a chunked SSE stream with a
    `: connected` priming comment and `: keep-alive` comments every 15 seconds; requests
    without `Accept: text/event-stream` receive `406`.
  - Streams close on client disconnect, `DELETE /mcp` for the session, or server shutdown.
    `Mcp-Session-Id` is optional on `GET` and validated when present (`404` for unknown
    sessions).
  - `POST` responses use `Content-Type: text/event-stream` when `Accept` prefers
    `text/event-stream` over `application/json`; responses and JSON-RPC protocol errors are
    emitted as `event: message` with a `data:` line.
  - `tools/call` over SSE emits an `: accepted` comment before execution; cancelled calls
    end the stream without a response event.
- Integration tests for the GET stream lifecycle, SSE POST responses, and SSE cancellation.

## [1.4.0] - 2026-12-31

### Added

- MCP prompts: every visible command is exposed as a prompt in the generated manifest
  (`prompts` array), named by its path with underscores, with a title, description, and an
  optional `request` argument.
- `prompts/list` and `prompts/get` on both the stdio and Streamable HTTP transports, with a
  `prompts` capability advertised during initialization.
- Prompt messages are generated from the same command model as `--help` and end with an
  instruction to call the matching MCP tool; a supplied `request` argument appends a
  `User request: ...` line. Unknown prompts, missing names, and non-string arguments return
  JSON-RPC `-32602`.
- Integration tests for prompts over stdio and HTTP, and updated generated snapshots.

## [1.3.0] - 2026-12-31

### Added

- MCP Streamable HTTP transport: `mcp --http [--host <HOST>] [--port <PORT>]`
  (default `127.0.0.1:3000`, endpoint `/mcp` with `/` as an alias), implemented with
  `TcpListener` and no third-party dependencies.
- HTTP sessions: `initialize` returns an `Mcp-Session-Id` header; requests with that
  header are tracked, unknown sessions return `404`, and `DELETE /mcp` terminates a
  session (`204`) while cancelling its pending tool calls.
- Request validation: loopback-only `Origin`, `MCP-Protocol-Version`, `Content-Type`,
  and `Accept`; chunked request bodies; 8 MB body limit; JSON-RPC responses with
  `application/json`; notifications return `202 Accepted`.
- `GET /mcp` returns `405 Method Not Allowed` with `Allow: POST, DELETE`.
- Cancelled HTTP tool calls complete the pending HTTP request with `202` and no
  JSON-RPC response.
- Public API: `RunesHelaMcpServer.RunHttp(...)`.
- `mcp --host` and `--port` imply `--http`; `mcp --help` documents the HTTP options;
  invalid ports and `--http` conflicts produce structured usage errors.
- HTTP integration tests covering sessions, negotiation, header validation, chunked
  bodies, concurrent isolated calls, and cancellation.

## [1.2.0] - 2026-12-31

### Added

- MCP protocol version negotiation: `initialize` echoes supported versions
  (`2025-06-18`, `2025-03-26`, `2024-11-05`) and falls back to `2025-06-18` for
  unknown or missing versions. The latest version is exposed as
  `RunesHelaMcpServer.LatestProtocolVersion`.
- Concurrent `tools/call` processing with isolated stdout/stderr capture, plus
  console routing that keeps the JSON-RPC stream clean.
- `notifications/cancelled` support: in-flight tool calls receive the cancellation
  token injected into the command, and no response is sent for cancelled requests.
- MCP resources: `resources/list` and `resources/read` expose
  `runeshela://describe`, `runeshela://docs`, `runeshela://schema`, and
  `runeshela://help`.
- Every tool in the manifest now carries an `outputSchema` for
  `structuredContent.exitCode`, and annotations include a `title`.
- `mcp --install [--client <CLIENT>] [--path <FILE>] [--print]` writes or prints
  client configuration for `claude-code` (default), `claude-desktop`, `cursor`,
  `vscode`, and `codex`, merging into existing JSON/TOML files.
- `mcp --help` documents server and install options.
- New runtime APIs: `RunesHelaMcpInstaller`, a cancellation-aware
  `RunesHelaMcpServer.Run` overload, and `RunesHelaConsole` values scoped per
  asynchronous flow.
- New error codes: `RHL_USAGE_UNKNOWN_MCP_CLIENT`, `RHL_USAGE_CONFLICTING_OPTIONS`,
  and `RHL_MCP_CONFIG_INVALID`.

### Changed

- Generated entry points now call the cancellation-aware MCP server overload and
  pass the generated `describe`, docs, schema, and root help artifacts as resources.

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
