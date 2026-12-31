using RunesHela;
using Xunit;

namespace RunesHela.Tests;

[CollectionDefinition("runtime", DisableParallelization = true)]
public sealed class RuntimeConsoleCollection
{
}

[Collection("runtime")]
public sealed class RunesHelaOutputTests : IDisposable
{
    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();
    private readonly IConsole _previousConsole;

    public RunesHelaOutputTests()
    {
        _previousConsole = RunesHelaConsole.Current;
        RunesHelaConsole.Current = new CaptureConsole(_out, _error);
        RunesHelaOutput.Configure(Array.Empty<string>());
    }

    public void Dispose()
    {
        RunesHelaConsole.Current = _previousConsole;
        RunesHelaOutput.Configure(Array.Empty<string>());
    }

    [Fact]
    public void TextTableAlignsColumnsAndRightAlignsNumbers()
    {
        RunesHelaOutput.WriteTable(new[] { "name", "count" }, SampleRows());

        Assert.Equal(
            "NAME   COUNT\n"
            + "alpha      2\n"
            + "b         10\n",
            OutText);
    }

    [Fact]
    public void TableFormatHonorsNoHeader()
    {
        RunesHelaOutput.Configure(new[] { "--no-header" });

        RunesHelaOutput.WriteTable(new[] { "name", "count" }, SampleRows());

        Assert.Equal("alpha      2\nb         10\n", OutText);
    }

    [Fact]
    public void JsonTableUsesObjectsAndFieldProjectionOrder()
    {
        RunesHelaOutput.Configure(new[] { "--format", "json" });

        RunesHelaOutput.WriteTable(new[] { "name", "count" }, SampleRows());
        Assert.Equal(
            "[{\"name\":\"alpha\",\"count\":2},{\"name\":\"b\",\"count\":10}]\n",
            OutText);

        _out.GetStringBuilder().Clear();
        RunesHelaOutput.Configure(new[] { "--format", "json", "--fields", "count,name" });

        RunesHelaOutput.WriteTable(new[] { "name", "count" }, SampleRows());
        Assert.Equal(
            "[{\"count\":2,\"name\":\"alpha\"},{\"count\":10,\"name\":\"b\"}]\n",
            OutText);
    }

    [Fact]
    public void PrettyJsonIndentsNestedTable()
    {
        RunesHelaOutput.Configure(new[] { "--format", "json", "--pretty" });

        RunesHelaOutput.WriteTable(new[] { "name", "count" }, SampleRows());

        var expected =
            "[\n"
            + "  {\n"
            + "    \"name\": \"alpha\",\n"
            + "    \"count\": 2\n"
            + "  },\n"
            + "  {\n"
            + "    \"name\": \"b\",\n"
            + "    \"count\": 10\n"
            + "  }\n"
            + "]\n";

        Assert.Equal(expected, OutText);
    }

    [Fact]
    public void NdjsonTableEmitsOneObjectPerLine()
    {
        RunesHelaOutput.Configure(new[] { "--format", "ndjson" });

        RunesHelaOutput.WriteTable(new[] { "name", "count" }, SampleRows());

        Assert.Equal(
            "{\"name\":\"alpha\",\"count\":2}\n"
            + "{\"name\":\"b\",\"count\":10}\n",
            OutText);
    }

    [Fact]
    public void TextRecordAlignsKeysAndOmitsEmptyValues()
    {
        RunesHelaOutput.WriteRecord(
            ("name", "Ada"),
            ("count", 2),
            ("loud", true),
            ("token", RunesHelaValue.Null));

        Assert.Equal(
            "name:  Ada\n"
            + "count: 2\n"
            + "loud:  true\n"
            + "token:\n",
            OutText);
    }

    [Fact]
    public void TableRecordEmitsTwoColumns()
    {
        RunesHelaOutput.Configure(new[] { "--format", "table" });

        RunesHelaOutput.WriteRecord(("name", "Ada"), ("count", 2));

        Assert.Equal(
            "KEY    VALUE\n"
            + "name   Ada\n"
            + "count  2\n",
            OutText);
    }

    [Fact]
    public void JsonRecordSupportsProjectionAndNulls()
    {
        RunesHelaOutput.Configure(new[] { "--format", "json", "--fields", "count,name" });

        RunesHelaOutput.WriteRecord(("name", "Ada"), ("count", 2), ("missing", RunesHelaValue.Null));

        Assert.Equal("{\"count\":2,\"name\":\"Ada\"}\n", OutText);

        _out.GetStringBuilder().Clear();
        RunesHelaOutput.Configure(new[] { "--format", "ndjson" });

        RunesHelaOutput.WriteRecord(("name", "Ada"), ("count", 2), ("missing", RunesHelaValue.Null));

        Assert.Equal("{\"name\":\"Ada\",\"count\":2,\"missing\":null}\n", OutText);
    }

    [Fact]
    public void WriteJsonBuildsNestedDocumentsWithEscaping()
    {
        RunesHelaOutput.Configure(new[] { "--pretty" });

        RunesHelaOutput.WriteJson(writer =>
        {
            writer.StartObject()
                .Name("name").Value("a\"b\n")
                .Name("n").Value(3)
                .Name("items").StartArray().Value(true).Null().EndArray()
                .Name("nested").StartObject().Name("x").Value(1.5).EndObject()
                .EndObject();
        });

        var expected =
            "{\n"
            + "  \"name\": \"a\\\"b\\n\",\n"
            + "  \"n\": 3,\n"
            + "  \"items\": [\n"
            + "    true,\n"
            + "    null\n"
            + "  ],\n"
            + "  \"nested\": {\n"
            + "    \"x\": 1.5\n"
            + "  }\n"
            + "}\n";

        Assert.Equal(expected, OutText);
    }

    [Fact]
    public void ConfigureParsesGlobalOutputOptions()
    {
        RunesHelaOutput.Configure(new[]
        {
            "--format=table",
            "--fields", "name, count",
            "--fields=extra,name",
            "--quiet",
            "--verbose",
            "--pretty",
            "--no-header",
        });

        Assert.Equal(RunesHelaOutputFormat.Table, RunesHelaOutput.Format);
        Assert.Equal(new[] { "name", "count", "extra" }, RunesHelaOutput.Fields);
        Assert.True(RunesHelaOutput.Quiet);
        Assert.True(RunesHelaOutput.Verbose);
        Assert.True(RunesHelaOutput.Pretty);
        Assert.True(RunesHelaOutput.NoHeader);
        Assert.True(RunesHelaOutput.IsTable);

        RunesHelaOutput.Configure(new[] { "--json" });
        Assert.Equal(RunesHelaOutputFormat.Json, RunesHelaOutput.Format);
        Assert.True(RunesHelaOutput.IsJson);

        RunesHelaOutput.Configure(new[] { "--format", "ndjson" });
        Assert.Equal(RunesHelaOutputFormat.Ndjson, RunesHelaOutput.Format);
        Assert.True(RunesHelaOutput.IsJson);

        RunesHelaOutput.Configure(new[] { "--format", "table", "--json" });
        Assert.Equal(RunesHelaOutputFormat.Json, RunesHelaOutput.Format);

        RunesHelaOutput.Configure(new[] { "--format", "yaml" });
        Assert.Equal(RunesHelaOutputFormat.Text, RunesHelaOutput.Format);
    }

    [Fact]
    public void WriteVerboseRespectsVerboseAndQuiet()
    {
        RunesHelaOutput.WriteVerbose("hidden");
        Assert.Equal(string.Empty, ErrorText);

        RunesHelaOutput.Configure(new[] { "--verbose" });
        RunesHelaOutput.WriteVerbose("trace");
        Assert.Equal("trace\n", ErrorText);

        _error.GetStringBuilder().Clear();
        RunesHelaOutput.Configure(new[] { "--verbose", "--quiet" });
        RunesHelaOutput.WriteVerbose("hidden");
        Assert.Equal(string.Empty, ErrorText);
    }

    [Fact]
    public void TableUsesDisplayWidthForCjkText()
    {
        RunesHelaOutput.WriteTable(
            new[] { "名称", "数量" },
            new[]
            {
                new RunesHelaValue[] { "甲", 1 },
                new RunesHelaValue[] { "测试", 22 },
            });

        var expected = "名称  数量\n"
            + "甲" + new string(' ', 7) + "1\n"
            + "测试" + new string(' ', 4) + "22\n";

        Assert.Equal(expected, OutText);
    }

    [Fact]
    public void ValuesRenderJsonAndTextCanonically()
    {
        Assert.Equal(string.Empty, RunesHelaValue.Null.ToString());
        Assert.Equal("true", ((RunesHelaValue)true).ToString());
        Assert.Equal("2", ((RunesHelaValue)2).ToString());
        Assert.Equal("1.5", ((RunesHelaValue)1.5).ToString());
        Assert.Equal("NaN", ((RunesHelaValue)double.NaN).ToString());
        Assert.Equal(
            "6f9619ff-8b86-d011-b42d-00c04fc964ff",
            ((RunesHelaValue)Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff")).ToString());

        RunesHelaOutput.Configure(new[] { "--format", "json" });
        RunesHelaOutput.WriteRecord(("n", 2), ("ok", false), ("missing", RunesHelaValue.Null));

        Assert.Equal("{\"n\":2,\"ok\":false,\"missing\":null}\n", OutText);
    }

    private static RunesHelaValue[][] SampleRows()
    {
        return new[]
        {
            new RunesHelaValue[] { "alpha", 2 },
            new RunesHelaValue[] { "b", 10 },
        };
    }

    private string OutText => Normalize(_out.ToString());

    private string ErrorText => Normalize(_error.ToString());

    private static string Normalize(string text)
    {
        return text.Replace("\r\n", "\n");
    }

    private sealed class CaptureConsole : IConsole
    {
        public CaptureConsole(TextWriter output, TextWriter error)
        {
            Out = output;
            Error = error;
        }

        public TextWriter Out { get; }

        public TextWriter Error { get; }

        public bool IsOutputRedirected => true;
    }
}
