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

The manifest lists one tool per command with annotations derived from `[Command]`, plus
`x-runeshela-*` extension fields for defaults, ENV variables, config keys, and exit codes.

## stdio server

```text
app mcp --stdio
```

The server speaks JSON-RPC 2.0 over stdin/stdout and implements `initialize`, `tools/list`, and
`tools/call`.

```json
{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}
{"jsonrpc":"2.0","id":2,"method":"tools/list"}
{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"greet","arguments":{"name":"Ada","count":2}}}
```

Tool results carry stdout and stderr as text content, `isError`, and
`structuredContent.exitCode`.

## Protocol errors versus command failures

| Code | Meaning |
|---:|---|
| -32700 | Parse error |
| -32600 | Invalid Request |
| -32601 | Method not found |
| -32602 | Unknown tool or argument |

`tools/call` never converts CLI failures into protocol errors: a usage error becomes
`isError: true` with `structuredContent.exitCode = 2`, and a configuration error becomes `3`.
Agents can therefore retry using the same rules as a human or a script.

## Destructive tools

A destructive command requires `"yes": true` in the call arguments. Without it the call returns
a failure result instead of blocking on interactive input.

## Known limitations

- Requests are processed sequentially.
- `notifications/cancelled` is not honored yet.

## Related

- [Artifacts](artifacts.md)
- [Error codes](../errors.md)
