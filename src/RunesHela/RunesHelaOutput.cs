using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace RunesHela;

/// <summary>
/// Output formats supported by the built-in output layer.
/// </summary>
public enum RunesHelaOutputFormat
{
    /// <summary>Human-readable text. Tables use aligned columns and records use <c>key: value</c> lines.</summary>
    Text,

    /// <summary>Compact or pretty-printed JSON.</summary>
    Json,

    /// <summary>Aligned tabular text.</summary>
    Table,

    /// <summary>Newline-delimited JSON, one value per line.</summary>
    Ndjson,
}

/// <summary>
/// A typed value rendered by <see cref="RunesHelaOutput"/>.
/// </summary>
public readonly struct RunesHelaValue
{
    private const byte KindNull = 0;
    private const byte KindString = 1;
    private const byte KindBoolean = 2;
    private const byte KindNumber = 3;

    private readonly string? _text;
    private readonly byte _kind;

    private RunesHelaValue(byte kind, string? text)
    {
        _kind = kind;
        _text = text;
    }

    /// <summary>Gets a null value.</summary>
    public static RunesHelaValue Null => default;

    /// <summary>Gets a value indicating whether the value is null.</summary>
    public bool IsNull => _kind == KindNull;

    internal bool IsNumber => _kind == KindNumber;

    /// <summary>Creates a string value.</summary>
    /// <param name="value">The string, or <see langword="null"/> for a null value.</param>
    /// <returns>The value.</returns>
    public static RunesHelaValue From(string? value)
    {
        return value is null ? Null : new RunesHelaValue(KindString, value);
    }

    /// <summary>Creates a boolean value.</summary>
    /// <param name="value">The boolean.</param>
    /// <returns>The value.</returns>
    public static RunesHelaValue From(bool value)
    {
        return new RunesHelaValue(KindBoolean, value ? "true" : "false");
    }

    /// <summary>Creates an integer value.</summary>
    /// <param name="value">The integer.</param>
    /// <returns>The value.</returns>
    public static RunesHelaValue From(int value)
    {
        return new RunesHelaValue(KindNumber, value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Creates a long integer value.</summary>
    /// <param name="value">The long integer.</param>
    /// <returns>The value.</returns>
    public static RunesHelaValue From(long value)
    {
        return new RunesHelaValue(KindNumber, value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Creates a floating-point value.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The value.</returns>
    public static RunesHelaValue From(double value)
    {
        if (!double.IsFinite(value))
        {
            return new RunesHelaValue(KindString, value.ToString(CultureInfo.InvariantCulture));
        }

        return new RunesHelaValue(KindNumber, value.ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>Creates a decimal value.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The value.</returns>
    public static RunesHelaValue From(decimal value)
    {
        return new RunesHelaValue(KindNumber, value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Creates a GUID value.</summary>
    /// <param name="value">The GUID.</param>
    /// <returns>The value.</returns>
    public static RunesHelaValue From(Guid value)
    {
        return new RunesHelaValue(KindString, value.ToString("D"));
    }

    /// <summary>Creates a timestamp value in round-trip ISO 8601 format.</summary>
    /// <param name="value">The timestamp.</param>
    /// <returns>The value.</returns>
    public static RunesHelaValue From(DateTime value)
    {
        return new RunesHelaValue(KindString, value.ToString("O", CultureInfo.InvariantCulture));
    }

    /// <summary>Creates a timestamp value in round-trip ISO 8601 format.</summary>
    /// <param name="value">The timestamp.</param>
    /// <returns>The value.</returns>
    public static RunesHelaValue From(DateTimeOffset value)
    {
        return new RunesHelaValue(KindString, value.ToString("O", CultureInfo.InvariantCulture));
    }

    /// <summary>Returns the display text used by human-readable formats.</summary>
    /// <returns>The text, or an empty string for a null value.</returns>
    public override string ToString()
    {
        return _text ?? string.Empty;
    }

    /// <summary>Converts a string to a value.</summary>
    /// <param name="value">The string.</param>
    public static implicit operator RunesHelaValue(string? value)
    {
        return From(value);
    }

    /// <summary>Converts a boolean to a value.</summary>
    /// <param name="value">The boolean.</param>
    public static implicit operator RunesHelaValue(bool value)
    {
        return From(value);
    }

    /// <summary>Converts an integer to a value.</summary>
    /// <param name="value">The integer.</param>
    public static implicit operator RunesHelaValue(int value)
    {
        return From(value);
    }

    /// <summary>Converts a long integer to a value.</summary>
    /// <param name="value">The long integer.</param>
    public static implicit operator RunesHelaValue(long value)
    {
        return From(value);
    }

    /// <summary>Converts a floating-point number to a value.</summary>
    /// <param name="value">The number.</param>
    public static implicit operator RunesHelaValue(double value)
    {
        return From(value);
    }

    /// <summary>Converts a decimal number to a value.</summary>
    /// <param name="value">The number.</param>
    public static implicit operator RunesHelaValue(decimal value)
    {
        return From(value);
    }

    /// <summary>Converts a GUID to a value.</summary>
    /// <param name="value">The GUID.</param>
    public static implicit operator RunesHelaValue(Guid value)
    {
        return From(value);
    }

    /// <summary>Converts a timestamp to a value.</summary>
    /// <param name="value">The timestamp.</param>
    public static implicit operator RunesHelaValue(DateTime value)
    {
        return From(value);
    }

    /// <summary>Converts a timestamp to a value.</summary>
    /// <param name="value">The timestamp.</param>
    public static implicit operator RunesHelaValue(DateTimeOffset value)
    {
        return From(value);
    }

    internal void WriteJson(StringBuilder builder)
    {
        switch (_kind)
        {
            case KindNull:
                builder.Append("null");
                break;

            case KindBoolean:
            case KindNumber:
                builder.Append(_text);
                break;

            default:
                JsonWriter.WriteString(builder, _text ?? string.Empty);
                break;
        }
    }
}

/// <summary>
/// Builds nested JSON output for <see cref="RunesHelaOutput.WriteJson"/>.
/// </summary>
public sealed class RunesHelaJsonWriter
{
    private readonly StringBuilder _builder = new();
    private readonly bool _pretty;
    private readonly List<Frame> _frames = new();
    private bool _afterName;

    internal RunesHelaJsonWriter(bool pretty)
    {
        _pretty = pretty;
    }

    /// <summary>Starts an object.</summary>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter StartObject()
    {
        BeginValue();
        _builder.Append('{');
        _frames.Add(new Frame(isObject: true));
        return this;
    }

    /// <summary>Ends the current object.</summary>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter EndObject()
    {
        EndContainer('}', isObject: true);
        return this;
    }

    /// <summary>Starts an array.</summary>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter StartArray()
    {
        BeginValue();
        _builder.Append('[');
        _frames.Add(new Frame(isObject: false));
        return this;
    }

    /// <summary>Ends the current array.</summary>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter EndArray()
    {
        EndContainer(']', isObject: false);
        return this;
    }

    /// <summary>Writes a property name inside the current object.</summary>
    /// <param name="name">The property name.</param>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter Name(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (_frames.Count == 0 || !_frames[_frames.Count - 1].IsObject)
        {
            throw new InvalidOperationException("A property name can only be written inside an object.");
        }

        var frame = _frames[_frames.Count - 1];
        BeginMember(frame);
        JsonWriter.WriteString(_builder, name);
        _builder.Append(':');

        if (_pretty)
        {
            _builder.Append(' ');
        }

        _afterName = true;
        return this;
    }

    /// <summary>Writes a string value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter Value(string? value)
    {
        BeginValue();

        if (value is null)
        {
            _builder.Append("null");
        }
        else
        {
            JsonWriter.WriteString(_builder, value);
        }

        return this;
    }

    /// <summary>Writes a boolean value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter Value(bool value)
    {
        BeginValue();
        _builder.Append(value ? "true" : "false");
        return this;
    }

    /// <summary>Writes an integer value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter Value(int value)
    {
        BeginValue();
        _builder.Append(value.ToString(CultureInfo.InvariantCulture));
        return this;
    }

    /// <summary>Writes a long integer value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter Value(long value)
    {
        BeginValue();
        _builder.Append(value.ToString(CultureInfo.InvariantCulture));
        return this;
    }

    /// <summary>Writes a floating-point value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter Value(double value)
    {
        BeginValue();
        RunesHelaValue.From(value).WriteJson(_builder);
        return this;
    }

    /// <summary>Writes a decimal value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter Value(decimal value)
    {
        BeginValue();
        _builder.Append(value.ToString(CultureInfo.InvariantCulture));
        return this;
    }

    /// <summary>Writes a typed value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter Value(RunesHelaValue value)
    {
        BeginValue();
        value.WriteJson(_builder);
        return this;
    }

    /// <summary>Writes a null value.</summary>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter Null()
    {
        BeginValue();
        _builder.Append("null");
        return this;
    }

    /// <summary>Writes raw JSON without validation.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>This writer.</returns>
    public RunesHelaJsonWriter Raw(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        BeginValue();
        _builder.Append(json);
        return this;
    }

    internal string ToJson()
    {
        return _builder.ToString();
    }

    private void BeginValue()
    {
        if (_afterName)
        {
            _afterName = false;
            return;
        }

        if (_frames.Count == 0)
        {
            return;
        }

        BeginMember(_frames[_frames.Count - 1]);
    }

    private void BeginMember(Frame frame)
    {
        if (!frame.First)
        {
            _builder.Append(',');
        }

        if (_pretty)
        {
            _builder.Append('\n');
            Indent(_frames.Count);
        }

        frame.First = false;
    }

    private void EndContainer(char close, bool isObject)
    {
        if (_frames.Count == 0 || _frames[_frames.Count - 1].IsObject != isObject)
        {
            throw new InvalidOperationException("Mismatched JSON container.");
        }

        var frame = _frames[_frames.Count - 1];
        _frames.RemoveAt(_frames.Count - 1);

        if (_pretty && !frame.First)
        {
            _builder.Append('\n');
            Indent(_frames.Count);
        }

        _builder.Append(close);
    }

    private void Indent(int depth)
    {
        _builder.Append(' ', depth * 2);
    }

    private sealed class Frame
    {
        public Frame(bool isObject)
        {
            IsObject = isObject;
        }

        public bool IsObject { get; }

        public bool First { get; set; } = true;
    }
}

/// <summary>
/// Ambient output layer shared by generated commands. It renders structured data according to
/// the global <c>--format</c>, <c>--fields</c>, <c>--no-header</c>, and <c>--pretty</c> options.
/// </summary>
public static class RunesHelaOutput
{
    private static RunesHelaOutputFormat s_format = RunesHelaOutputFormat.Text;
    private static string[] s_fields = Array.Empty<string>();
    private static bool s_quiet;
    private static bool s_verbose;
    private static bool s_pretty;
    private static bool s_noHeader;

    /// <summary>Gets the active output format.</summary>
    public static RunesHelaOutputFormat Format => s_format;

    /// <summary>Gets a value indicating whether the active format is JSON or NDJSON.</summary>
    public static bool IsJson => s_format is RunesHelaOutputFormat.Json or RunesHelaOutputFormat.Ndjson;

    /// <summary>Gets a value indicating whether the active format is tabular.</summary>
    public static bool IsTable => s_format == RunesHelaOutputFormat.Table;

    /// <summary>Gets a value indicating whether standard output is redirected.</summary>
    public static bool IsRedirected => RunesHelaConsole.Current.IsOutputRedirected;

    /// <summary>Gets a value indicating whether <c>--quiet</c> was supplied.</summary>
    public static bool Quiet => s_quiet;

    /// <summary>Gets a value indicating whether <c>--verbose</c> or <c>-v</c> was supplied.</summary>
    public static bool Verbose => s_verbose;

    /// <summary>Gets a value indicating whether JSON output is pretty-printed.</summary>
    public static bool Pretty => s_pretty;

    /// <summary>Gets a value indicating whether table headers are suppressed.</summary>
    public static bool NoHeader => s_noHeader;

    /// <summary>Gets the requested output fields, in request order.</summary>
    public static IReadOnlyList<string> Fields => s_fields;

    /// <summary>
    /// Reads the global output options from command-line arguments and resets the output state.
    /// Called by generated entry points before a command runs.
    /// </summary>
    /// <param name="args">Command-line arguments, excluding the executable name.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static void Configure(ReadOnlySpan<string> args)
    {
        s_format = RunesHelaOutputFormat.Text;
        s_fields = Array.Empty<string>();
        s_quiet = false;
        s_verbose = false;
        s_pretty = false;
        s_noHeader = false;

        List<string>? fields = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];

            if (arg == "--")
            {
                break;
            }

            if (arg == "--json")
            {
                s_format = RunesHelaOutputFormat.Json;
                continue;
            }

            if (arg == "--quiet")
            {
                s_quiet = true;
                continue;
            }

            if (arg == "--verbose" || arg == "-v")
            {
                s_verbose = true;
                continue;
            }

            if (arg == "--pretty")
            {
                s_pretty = true;
                continue;
            }

            if (arg == "--no-header")
            {
                s_noHeader = true;
                continue;
            }

            if (arg == "--format")
            {
                if (i + 1 < args.Length && args[i + 1] != "--")
                {
                    i++;

                    if (TryParseFormat(args[i], out var format))
                    {
                        s_format = format;
                    }
                }

                continue;
            }

            if (arg.StartsWith("--format=", StringComparison.Ordinal))
            {
                if (TryParseFormat(arg.AsSpan(9), out var format))
                {
                    s_format = format;
                }

                continue;
            }

            if (arg == "--fields")
            {
                if (i + 1 < args.Length && args[i + 1] != "--")
                {
                    i++;
                    AddFields(ref fields, args[i]);
                }

                continue;
            }

            if (arg.StartsWith("--fields=", StringComparison.Ordinal))
            {
                AddFields(ref fields, arg.Substring(9));
                continue;
            }
        }

        if (fields is not null && fields.Count > 0)
        {
            s_fields = fields.ToArray();
        }
    }

    /// <summary>Writes a raw line to standard output.</summary>
    /// <param name="text">The text, or <see langword="null"/> for a blank line.</param>
    public static void WriteLine(string? text = null)
    {
        RunesHelaConsole.Current.Out.WriteLine(text);
    }

    /// <summary>Writes a diagnostic line to standard error when <c>--verbose</c> is set and <c>--quiet</c> is not.</summary>
    /// <param name="message">The message.</param>
    public static void WriteVerbose(string message)
    {
        if (!s_verbose || s_quiet || string.IsNullOrEmpty(message))
        {
            return;
        }

        RunesHelaConsole.Current.Error.WriteLine(message);
    }

    /// <summary>
    /// Writes a single record. JSON formats emit an object, text emits aligned <c>key: value</c> lines,
    /// and table format emits a two-column table.
    /// </summary>
    /// <param name="fields">The record fields in display order.</param>
    public static void WriteRecord(params (string Name, RunesHelaValue Value)[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        var selected = SelectFields(fields);
        var writer = RunesHelaConsole.Current.Out;

        if (s_format == RunesHelaOutputFormat.Json)
        {
            var json = new RunesHelaJsonWriter(s_pretty);
            WriteJsonRecord(json, selected);
            writer.WriteLine(json.ToJson());
            return;
        }

        if (s_format == RunesHelaOutputFormat.Ndjson)
        {
            var json = new RunesHelaJsonWriter(pretty: false);
            WriteJsonRecord(json, selected);
            writer.WriteLine(json.ToJson());
            return;
        }

        if (s_format == RunesHelaOutputFormat.Table)
        {
            WriteRecordAsTable(writer, selected);
            return;
        }

        var width = 0;

        foreach (var field in selected)
        {
            width = Math.Max(width, DisplayWidth(field.Name));
        }

        foreach (var field in selected)
        {
            var text = field.Value.ToString();
            var line = field.Name + ":";

            if (text.Length > 0)
            {
                line += " " + new string(' ', width - DisplayWidth(field.Name)) + text;
            }

            writer.WriteLine(line);
        }
    }

    /// <summary>
    /// Writes a table. JSON formats emit an array of objects, NDJSON emits one object per line, and
    /// text and table formats emit aligned columns with a header row unless <c>--no-header</c> is set.
    /// </summary>
    /// <param name="columns">The column names.</param>
    /// <param name="rows">The rows, each matching the column order.</param>
    public static void WriteTable(
        IReadOnlyList<string> columns,
        IEnumerable<IReadOnlyList<RunesHelaValue>> rows)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(rows);

        var indexes = SelectColumns(columns);
        var writer = RunesHelaConsole.Current.Out;

        if (s_format == RunesHelaOutputFormat.Json)
        {
            var json = new RunesHelaJsonWriter(s_pretty);
            json.StartArray();

            foreach (var row in rows)
            {
                WriteJsonRow(json, columns, indexes, row);
            }

            json.EndArray();
            writer.WriteLine(json.ToJson());
            return;
        }

        if (s_format == RunesHelaOutputFormat.Ndjson)
        {
            foreach (var row in rows)
            {
                var json = new RunesHelaJsonWriter(pretty: false);
                WriteJsonRow(json, columns, indexes, row);
                writer.WriteLine(json.ToJson());
            }

            return;
        }

        var materialized = new List<IReadOnlyList<RunesHelaValue>>();

        foreach (var row in rows)
        {
            materialized.Add(row);
        }

        if (indexes.Length == 0)
        {
            return;
        }

        var widths = new int[indexes.Length];
        var numeric = new bool[indexes.Length];

        for (var c = 0; c < indexes.Length; c++)
        {
            widths[c] = DisplayWidth(columns[indexes[c]].ToUpperInvariant());
            numeric[c] = true;
            var seen = false;

            foreach (var row in materialized)
            {
                if (indexes[c] >= row.Count || row[indexes[c]].IsNull)
                {
                    continue;
                }

                seen = true;
                var value = row[indexes[c]];
                widths[c] = Math.Max(widths[c], DisplayWidth(Sanitize(value.ToString())));

                if (!value.IsNumber)
                {
                    numeric[c] = false;
                }
            }

            if (!seen)
            {
                numeric[c] = false;
            }
        }

        if (!s_noHeader)
        {
            var headers = new string[indexes.Length];

            for (var c = 0; c < indexes.Length; c++)
            {
                headers[c] = columns[indexes[c]].ToUpperInvariant();
            }

            writer.WriteLine(FormatRow(headers, widths, numeric));
        }

        foreach (var row in materialized)
        {
            var cells = new string[indexes.Length];

            for (var c = 0; c < indexes.Length; c++)
            {
                cells[c] = indexes[c] < row.Count ? Sanitize(row[indexes[c]].ToString()) : string.Empty;
            }

            writer.WriteLine(FormatRow(cells, widths, numeric));
        }
    }

    /// <summary>
    /// Writes an arbitrary JSON document. This method always writes JSON regardless of <c>--format</c>
    /// and honors <c>--pretty</c>.
    /// </summary>
    /// <param name="write">The callback that builds the document.</param>
    public static void WriteJson(Action<RunesHelaJsonWriter> write)
    {
        ArgumentNullException.ThrowIfNull(write);

        var writer = new RunesHelaJsonWriter(s_pretty);
        write(writer);
        RunesHelaConsole.Current.Out.WriteLine(writer.ToJson());
    }

    private static bool TryParseFormat(ReadOnlySpan<char> value, out RunesHelaOutputFormat format)
    {
        if (value.Equals("json", StringComparison.OrdinalIgnoreCase))
        {
            format = RunesHelaOutputFormat.Json;
            return true;
        }

        if (value.Equals("ndjson", StringComparison.OrdinalIgnoreCase))
        {
            format = RunesHelaOutputFormat.Ndjson;
            return true;
        }

        if (value.Equals("table", StringComparison.OrdinalIgnoreCase))
        {
            format = RunesHelaOutputFormat.Table;
            return true;
        }

        if (value.Equals("text", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("plain", StringComparison.OrdinalIgnoreCase))
        {
            format = RunesHelaOutputFormat.Text;
            return true;
        }

        format = RunesHelaOutputFormat.Text;
        return false;
    }

    private static void AddFields(ref List<string>? fields, string value)
    {
        foreach (var part in value.Split(','))
        {
            var name = part.Trim();

            if (name.Length == 0)
            {
                continue;
            }

            fields ??= new List<string>();
            var exists = false;

            foreach (var existing in fields)
            {
                if (string.Equals(existing, name, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
            {
                fields.Add(name);
            }
        }
    }

    private static (string Name, RunesHelaValue Value)[] SelectFields(
        (string Name, RunesHelaValue Value)[] fields)
    {
        if (s_fields.Length == 0)
        {
            return fields;
        }

        var selected = new List<(string Name, RunesHelaValue Value)>();

        foreach (var requested in s_fields)
        {
            foreach (var field in fields)
            {
                if (string.Equals(field.Name, requested, StringComparison.OrdinalIgnoreCase))
                {
                    selected.Add(field);
                    break;
                }
            }
        }

        return selected.ToArray();
    }

    private static int[] SelectColumns(IReadOnlyList<string> columns)
    {
        if (s_fields.Length == 0)
        {
            var all = new int[columns.Count];

            for (var i = 0; i < all.Length; i++)
            {
                all[i] = i;
            }

            return all;
        }

        var selected = new List<int>();

        foreach (var requested in s_fields)
        {
            for (var i = 0; i < columns.Count; i++)
            {
                if (string.Equals(columns[i], requested, StringComparison.OrdinalIgnoreCase))
                {
                    selected.Add(i);
                    break;
                }
            }
        }

        return selected.ToArray();
    }

    private static void WriteJsonRecord(
        RunesHelaJsonWriter json,
        (string Name, RunesHelaValue Value)[] fields)
    {
        json.StartObject();

        foreach (var field in fields)
        {
            json.Name(field.Name).Value(field.Value);
        }

        json.EndObject();
    }

    private static void WriteJsonRow(
        RunesHelaJsonWriter json,
        IReadOnlyList<string> columns,
        int[] indexes,
        IReadOnlyList<RunesHelaValue> row)
    {
        json.StartObject();

        foreach (var index in indexes)
        {
            if (index >= row.Count)
            {
                json.Name(columns[index]).Null();
            }
            else
            {
                json.Name(columns[index]).Value(row[index]);
            }
        }

        json.EndObject();
    }

    private static void WriteRecordAsTable(TextWriter writer, (string Name, RunesHelaValue Value)[] fields)
    {
        var keyWidth = DisplayWidth("KEY");

        foreach (var field in fields)
        {
            keyWidth = Math.Max(keyWidth, DisplayWidth(field.Name));
        }

        if (!s_noHeader)
        {
            writer.Write("KEY");
            writer.Write(new string(' ', keyWidth - DisplayWidth("KEY")));
            writer.WriteLine("  VALUE");
        }

        foreach (var field in fields)
        {
            var value = Sanitize(field.Value.ToString());

            if (value.Length == 0)
            {
                writer.WriteLine(field.Name);
                continue;
            }

            writer.Write(field.Name);
            writer.Write(new string(' ', keyWidth - DisplayWidth(field.Name)));
            writer.Write("  ");
            writer.WriteLine(value);
        }
    }

    private static string FormatRow(IReadOnlyList<string> cells, int[] widths, bool[] numeric)
    {
        var builder = new StringBuilder();

        for (var c = 0; c < widths.Length; c++)
        {
            var text = cells[c];

            if (c > 0)
            {
                builder.Append("  ");
            }

            var padding = widths[c] - DisplayWidth(text);

            if (numeric[c])
            {
                builder.Append(' ', padding);
                builder.Append(text);
            }
            else
            {
                builder.Append(text);
                builder.Append(' ', padding);
            }
        }

        return builder.ToString().TrimEnd();
    }

    private static string Sanitize(string value)
    {
        if (value.IndexOf('\n') < 0 && value.IndexOf('\r') < 0)
        {
            return value;
        }

        return value.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
    }

    private static int DisplayWidth(string value)
    {
        var width = 0;

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];

            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                width += 2;
                i++;
                continue;
            }

            width += char.IsLowSurrogate(c) ? 0 : IsWide(c) ? 2 : IsZeroWidth(c) ? 0 : 1;
        }

        return width;
    }

    private static bool IsWide(char c)
    {
        return (c >= 0x1100 && c <= 0x115F) ||
               (c >= 0x2E80 && c <= 0xA4CF && c != 0x303F) ||
               (c >= 0xAC00 && c <= 0xD7A3) ||
               (c >= 0xF900 && c <= 0xFAFF) ||
               (c >= 0xFE30 && c <= 0xFE4F) ||
               (c >= 0xFF00 && c <= 0xFF60) ||
               (c >= 0xFFE0 && c <= 0xFFE6);
    }

    private static bool IsZeroWidth(char c)
    {
        return (c >= 0x0300 && c <= 0x036F) ||
               (c >= 0x200B && c <= 0x200F) ||
               (c >= 0xFE00 && c <= 0xFE0F) ||
               c == 0xFEFF;
    }
}
