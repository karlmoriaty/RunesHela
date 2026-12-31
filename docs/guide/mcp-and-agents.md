# MCP and agents

CLI consumers are shifting from "humans and scripts" to "humans, scripts, and agents". RunesHela
treats the agent contract as a first-class output.

## The agent contract

- Non-TTY output never contains ANSI escapes; data goes to stdout and diagnostics to stderr.
- Destructive commands (`IsDestructive = true`) fail immediately without `--yes` when
  interactive input is unavailable; they never hang.
- `describe` and `--help --json` expose the complete model for generation and repair.
- Errors carry stable codes, did-you-mean hints, `nextSteps`, and a `docsUrl`.
- Exit codes are part of the compatibility contract.

## Manifest

```text
app mcp --manifest
```

The manifest lists one tool per command with annotations derived from `[Command]`
(`title`, `readOnlyHint`, `destructiveHint`, `idempotentHint`, `openWorldHint`), an
`outputSchema` for `structuredContent`, and `x-runeshela-*` extension fields for defaults, ENV
variables, config keys, and exit codes.

`outputSchema` describes the structured tool result:

```json
{
  "type": "object",
  "properties": { "exitCode": { "type": "integer", "description": "Process exit code." } },
  "required": ["exitCode"],
  "additionalProperties": false
}
```

## stdio server

```text
app mcp --stdio
```

The server speaks JSON-RPC 2.0 over stdin/stdout. Data written by commands is captured so it
never corrupts the protocol stream.

### Protocol versions

`initialize` negotiates the protocol version:

- Supported: `2025-06-18` (latest), `2025-03-26`, `2024-11-05`.
- If the client requests a supported version, it is echoed back.
- If the client requests an unknown version or omits it, the server responds with `2025-06-18`.

`initialize` advertises the `tools` and `resources` capabilities:

```json
{
  "protocolVersion": "2025-06-18",
  "capabilities": {
    "tools": { "listChanged": false },
    "resources": { "listChanged": false, "subscribe": false }
  },
  "serverInfo": { "name": "mycli", "version": "1.2.0" }
}
```

### Methods

| Method | Behavior |
|---|---|
| `initialize` | Negotiates the protocol version and advertises capabilities |
| `notifications/initialized` | No response |
| `ping` | Returns `{}` |
| `tools/list` | Returns the tool array from the manifest |
| `tools/call` | Runs a command and returns `content`, `isError`, and `structuredContent.exitCode` |
| `resources/list` | Lists the generated resources below |
| `resources/read` | Returns `contents` for a `runeshela://` URI |
| `notifications/cancelled` | Cancels an in-flight `tools/call` by `requestId` |

```json
{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}
{"jsonrpc":"2.0","id":2,"method":"tools/list"}
{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"greet","arguments":{"name":"Ada","count":2}}}
```

Tool results carry stdout and stderr as text content, `isError`, and
`structuredContent.exitCode`.

### Resources

Generated applications expose their artifacts as MCP resources, so clients can read the full
model without calling a command:

| URI | MIME type | Contents |
|---|---|---|
| `runeshela://describe` | `application/json` | Full command model (`describe`) |
| `runeshela://docs` | `text/markdown` | Generated Markdown documentation |
| `runeshela://schema` | `application/schema+json` | Configuration JSON Schema |
| `runeshela://help` | `text/plain` | Root human-readable help |

### Concurrency and cancellation

- Tool calls run concurrently on the thread pool; `ping`, `tools/list`, and cancellation
  notifications continue to be served while a command is running.
- Each tool call gets its own captured stdout/stderr and cancellation token. Diagnostics and
  output from concurrent calls never interleave.
- Send `notifications/cancelled` with the target `requestId` to cancel. The token is passed to
  handlers that accept a `CancellationToken` (constructor injection), and no response is sent
  for a cancelled request, as the MCP specification requires.

```json
{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":3,"reason":"user cancelled"}}
```

## Installing into MCP clients

```text
app mcp --install
app mcp --install --client cursor
app mcp --install --client claude-desktop
app mcp --install --client codex
app mcp --install --client vscode --path ./custom/mcp.json
app mcp --install --print
```

`--install` registers the current executable with `args: ["mcp", "--stdio"]`, merges into an
existing configuration instead of overwriting it, and prints the target path.

| Client | Default target | Configuration key |
|---|---|---|
| `claude-code` (default) | `./.mcp.json` | `mcpServers` |
| `cursor` | `./.cursor/mcp.json` | `mcpServers` |
| `vscode` | `./.vscode/mcp.json` | `servers` (adds `"type": "stdio"`) |
| `claude-desktop` | Windows `%APPDATA%\Claude\claude_desktop_config.json`; macOS `~/Library/Application Support/Claude/claude_desktop_config.json`; Linux `~/.config/Claude/claude_desktop_config.json` | `mcpServers` |
| `codex` | `~/.codex/config.toml` | `[mcp_servers."<name>"]` |

Options: `--client <CLIENT>` selects the client, `--path <FILE>` overrides the target file,
`--print` prints the configuration without writing files. Passing `--client`, `--path`, or
`--print` implies `--install`. `--install` cannot be combined with `--stdio`.
An existing invalid JSON/TOML configuration fails with exit code `3` and is left untouched.

## Protocol errors versus command failures

| Code | Meaning |
|---:|---|
| -32700 | Parse error |
| -32600 | Invalid Request |
| -32601 | Method not found |
| -32602 | Unknown tool or argument |
| -32002 | Resource not found |

`tools/call` never converts CLI failures into protocol errors: a usage error becomes
`isError: true` with `structuredContent.exitCode = 2`, and a configuration error becomes `3`.
Agents can therefore retry using the same rules as a human or a script.

## Destructive tools

A destructive command requires `"yes": true` in the call arguments. Without it the call returns
a failure result instead of blocking on interactive input.

## Known limitations

- Prompts are not exposed yet; resources are read-only snapshots without subscriptions.
- Only the stdio transport is implemented; streamable HTTP is planned.

## Related

- [Artifacts](artifacts.md)
- [Structured output](output.md)
- [Error codes](../errors.md)
