# Structured output

RunesHela ships an output layer so commands do not hand-roll formatting. A handler describes
data once as a table, a record, or a JSON document; the framework renders it according to the
caller's global options. The same command then works for humans (`text`/`table`), scripts and
agents (`json`/`ndjson`), and terminal pipelines (`--fields`, `--no-header`).

## Global options

| Option | Values | Behavior |
|---|---|---|
| `--format <FORMAT>` | `text` (default), `plain`, `json`, `ndjson`, `table` | Selects how structured data is rendered |
| `--json` | — | Shorthand for `--format json` |
| `--fields <a,b>` | comma-separated names | Projects and orders fields/columns; repeatable |
| `--no-header` | — | Omits table header rows |
| `--pretty` | — | Indents JSON output |
| `--verbose`, `-v` | — | Enables `RunesHelaOutput.WriteVerbose` diagnostics |
| `--quiet` | — | Suppresses verbose diagnostics |

Options are accepted before or after the command and are listed in `--help`, `--help --json`,
`describe`, generated Markdown docs, and shell completions.

## Writing tables

```csharp
using RunesHela;

[Command("report", Description = "Writes a report.")]
public sealed class ReportCommand
{
    public int Run()
    {
        RunesHelaOutput.WriteTable(
            new[] { "name", "count" },
            new[]
            {
                new RunesHelaValue[] { "alpha", 2 },
                new RunesHelaValue[] { "beta", 10 },
            });

        return 0;
    }
}
```

| Format | Output |
|---|---|
| `text` / `plain` / `table` (default) | Aligned columns, uppercase header, numeric columns right-aligned, CJK-aware display width |
| `json` | `[{"name":"alpha","count":2},{"name":"beta","count":10}]` |
| `ndjson` | One JSON object per line |
| `--fields count,name` | Keeps only those columns in the requested order |
| `--no-header` | Suppresses the header row |
| `--pretty` | Indents JSON |

Empty or missing cells render as blanks in tables and `null` in JSON. Newlines in cell values
are flattened to spaces in human-readable formats.

## Writing records

```csharp
RunesHelaOutput.WriteRecord(
    ("name", "Ada"),
    ("count", 2),
    ("ok", true),
    ("token", RunesHelaValue.Null));
```

- `text` (default): aligned `key: value` lines; null values render as `key:`.
- `table`: two-column `KEY`/`VALUE` table.
- `json`: a single JSON object.
- `ndjson`: a single JSON object on one line.
- `--fields` projects and orders record fields as well.

## Nested JSON

`WriteJson` always writes JSON regardless of `--format` and honors `--pretty`:

```csharp
RunesHelaOutput.WriteJson(writer =>
{
    writer.StartObject()
        .Name("ok").Value(true)
        .Name("items").StartArray().Value(1).Value(2).EndArray()
        .EndObject();
});
```

`RunesHelaJsonWriter` supports objects, arrays, strings, booleans, integers, longs, doubles,
decimals, `RunesHelaValue`, `Null()`, and `Raw(json)`.

## Values

`RunesHelaValue` carries a null, string, boolean, or number so JSON keeps its types instead of
stringifying everything. Implicit conversions exist for `string`, `bool`, `int`, `long`,
`double`, `decimal`, `Guid`, `DateTime`, and `DateTimeOffset`. Numbers use invariant culture;
timestamps use ISO 8601 round-trip format (`O`).

## Diagnostics

`RunesHelaOutput.WriteVerbose("...")` writes to stderr only when `--verbose`/`-v` is supplied
and `--quiet` is not. Data always goes to stdout and diagnostics to stderr, so `--format json`
output stays machine-readable.

## State and testing

`RunesHelaOutput.Configure(args)` is called by generated entry points before each run and
resets the ambient output state. Tests can point `RunesHelaConsole.Current` at a capture console
and call the same APIs directly.

## Limitations

- `--fields` matches names case-insensitively and ignores names that are not present.
- `WriteJson` is an escape hatch: `--fields` does not project arbitrary JSON.
- `ndjson` output is always compact; `--pretty` applies to `json` and `WriteJson`.
