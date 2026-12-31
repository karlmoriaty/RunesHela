# Interactive prompts

The `RunesHela.Prompts` package adds terminal prompts that write to the ambient console's
error stream and read from its input stream. When standard input is redirected, every prompt
fails fast with `RunesHelaPromptException` instead of hanging, so scripts and agents never
block.

```csharp
using RunesHela.Prompts;

if (!RunesHelaPrompts.IsInteractive)
{
    // Fail with a usage error or pick non-interactive defaults.
}

var name = RunesHelaPrompts.Text("Name", defaultValue: "world");
var token = RunesHelaPrompts.Text("API token", secret: true);
var confirmed = RunesHelaPrompts.Confirm("Deploy?", defaultValue: false);
var target = RunesHelaPrompts.Select("Target", new[] { "staging", "production" }, defaultIndex: 0);
var features = RunesHelaPrompts.MultiSelect("Features", new[] { "api", "web", "worker" }, defaults: new[] { 0 });
```

## Behavior

| Prompt | Input | Result |
|---|---|---|
| `Confirm(message, defaultValue)` | `y`/`yes`/`n`/`no`, empty for default | `bool`; invalid answers re-prompt |
| `Text(message, defaultValue, secret)` | any line; empty uses the default or re-prompts | `string`; `secret` hides characters on a real terminal |
| `Select(message, options, defaultIndex)` | 1-based number or empty for default | zero-based index; invalid answers re-prompt |
| `MultiSelect(message, options, defaults)` | comma or space separated 1-based numbers or empty for defaults | ascending zero-based indexes |

- Prompts print to the console error stream; data written by the command stays on standard
  output.
- `RunesHelaPrompts.IsInteractive` returns `true` only when the ambient console's input is
  not redirected.
- Reaching end of input before an answer throws `RunesHelaPromptException` with a message
  naming the prompt.
- `Escape` cancels a secret prompt on a real terminal.

## Testing prompts

Combine `RunesHelaTestHost` from `RunesHela.Testing` with `Input` and
`InputRedirected = false` to exercise interactive paths:

```csharp
var result = await RunesHelaTestHost.RunAsync(
    new[] { "deploy" },
    new RunesHelaTestOptions { Input = "y\n", InputRedirected = false });
```

## Related

- [Testing and templates](testing.md)
- [Commands and binding](commands-and-binding.md)
