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
    "resources": { "listChanged": false, "subscribe": false },
    "prompts": { "listChanged": false }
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
| `prompts/list` | Lists one prompt per visible command |
| `prompts/get` | Returns the instruction message for a prompt |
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

## Prompts

Every visible command is also exposed as an MCP prompt. Prompt names use underscores for
nested paths (`parent_child_leaf`), matching tool names. Each prompt has one optional
`request` argument that describes what the user wants to do.

```json
{"jsonrpc":"2.0","id":10,"method":"prompts/list"}
{"jsonrpc":"2.0","id":11,"method":"prompts/get","params":{"name":"greet","arguments":{"request":"say hello twice"}}}
```

`prompts/list` returns standard prompt descriptors:

```json
{
  "prompts": [
    {
      "name": "greet",
      "title": "greet",
      "description": "Greets a person.",
      "arguments": [
        { "name": "request", "description": "What you want the command to do.", "required": false }
      ]
    }
  ]
}
```

`prompts/get` returns a single user message whose text is generated from the same command
model as `--help`: the `Use the ... command` preface, the complete help text, and a closing
instruction to call the matching MCP tool. When `request` is supplied, a `User request: ...`
line is appended. Unknown prompt names, missing names, and non-string arguments return
JSON-RPC error `-32602`.

```json
{
  "description": "Greets a person.",
  "messages": [
    {
      "role": "user",
      "content": { "type": "text", "text": "Use the `mycli greet` command.\n\nUsage: ..." }
    }
  ]
}
```

## Streamable HTTP transport

```text
app mcp --http
app mcp --http --host 0.0.0.0 --port 8080
app mcp --port 3000
```

`--http` starts a dependency-free Streamable HTTP server on `127.0.0.1:3000` by default.
`--host` and `--port` imply `--http`; `--port 0` picks an ephemeral port, and the actual
address is written to stderr on startup. `--http` cannot be combined with `--stdio` or
`--install`. Press Ctrl+C (or cancel the application token) to shut down cleanly.

- Endpoint: `POST /mcp` ( `/` is accepted as an alias). Query strings are ignored.
- Request body: one JSON-RPC message with `Content-Type: application/json`; chunked transfer
  encoding is supported. Bodies are limited to 8 MB.
- Response: `200 OK` with `application/json` for requests (or `text/event-stream` when the
  client prefers SSE); `202 Accepted` with an empty body for notifications and cancelled tool
  calls in JSON mode; `400` for malformed JSON or invalid requests.
- `initialize` responds with an `Mcp-Session-Id` header. Subsequent requests may include that
  header; unknown sessions receive `404`. `DELETE /mcp` with a valid session id terminates it
  (`204 No Content`) and cancels pending tool calls for that session.
- `MCP-Protocol-Version` is validated when present; unsupported values receive `400`.
- `Origin` is validated for browser clients: loopback origins (`http://localhost:*`,
  `http://127.0.0.1:*`, `http://[::1]:*`) are accepted and other origins receive `403`.
- `Accept` must include `application/json` or `text/event-stream` when provided; other values
  receive `406`. Other content types receive `415`.
- `GET /mcp` requires `Accept: text/event-stream` (otherwise `406`) and opens the server-sent
  events stream described below.
- Tool calls run concurrently with isolated stdout/stderr capture. Send
  `notifications/cancelled` with the target `requestId` (and the same `Mcp-Session-Id`) to
  cancel an in-flight call; the pending HTTP request then completes with `202` (JSON mode) or
  ends the SSE stream without a response event.

```text
curl -s http://127.0.0.1:3000/mcp \
  -H 'Content-Type: application/json' \
  -H 'Accept: application/json, text/event-stream' \
  -d '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}'
```

Client configuration for remote servers uses the endpoint URL (`http://127.0.0.1:3000/mcp`)
instead of `command`/`args`.

### Server-sent events

Both directions of the transport can use SSE:

- **GET stream:** `GET /mcp` with `Accept: text/event-stream` returns `200 OK`,
  `Content-Type: text/event-stream`, `Cache-Control: no-cache`, and chunked framing. The
  server sends an initial `: connected` comment and a `: keep-alive` comment every 15
  seconds. The stream stays open until the client disconnects, the session is terminated with
  `DELETE /mcp`, or the server shuts down. `Mcp-Session-Id` is optional on `GET`; when
  supplied it must be a known session (`404` otherwise), and deleting that session closes its
  streams.
- **POST responses:** when `Accept` lists `text/event-stream` before `application/json` (or
  requests only `text/event-stream`), the server answers allowed requests with
  `Content-Type: text/event-stream` instead of JSON. The JSON-RPC response is sent as a
  single `event: message` with a `data:` line; protocol errors (`-32601`, `-32602`, ...) use
  the same SSE form. For `tools/call`, the server first sends an `: accepted` comment so the
  client knows execution started, then the response event. A cancelled SSE tool call ends the
  stream without a response event. When `Accept` lists `application/json` first (the default
  for most MCP clients) or is absent, responses stay `application/json`.

```text
curl -N http://127.0.0.1:3000/mcp \
  -H 'Accept: text/event-stream' \
  -H 'Mcp-Session-Id: <session-id>'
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

- Resources and prompts are read-only static snapshots without subscriptions or
  `listChanged` notifications.
- SSE streams carry priming/heartbeat comments and per-request responses; server-initiated
  JSON-RPC notifications (logging, progress, list-changed) are not sent yet.

## Related

- [Artifacts](artifacts.md)
- [Structured output](output.md)
- [Error codes](../errors.md)
