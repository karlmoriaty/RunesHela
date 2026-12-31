using System.Text.Json;
using Xunit;

namespace RunesHela.Integration.Tests;

[Collection("console")]
public sealed class OutputTests
{
    [Fact]
    public async Task DefaultFormatRendersAlignedTable()
    {
        var result = await Cli.RunAsync(new[] { "report" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("NAME   COUNT\nalpha      2\nb         10\n", result.NormalizedOut);
        Assert.Equal(string.Empty, result.Error);
    }

    [Fact]
    public async Task JsonFormatProjectsAndOrdersFields()
    {
        var projected = await Cli.RunAsync(new[] { "report", "--format", "json", "--fields", "count,name" });

        Assert.Equal(0, projected.ExitCode);
        Assert.Equal(
            "[{\"count\":2,\"name\":\"alpha\"},{\"count\":10,\"name\":\"b\"}]\n",
            projected.NormalizedOut);

        var inline = await Cli.RunAsync(new[] { "--format=json", "--fields=count", "report" });

        Assert.Equal(0, inline.ExitCode);
        Assert.Equal("[{\"count\":2},{\"count\":10}]\n", inline.NormalizedOut);
    }

    [Fact]
    public async Task NdjsonFormatEmitsOneObjectPerLine()
    {
        var result = await Cli.RunAsync(new[] { "report", "--format", "ndjson" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            "{\"name\":\"alpha\",\"count\":2}\n{\"name\":\"b\",\"count\":10}\n",
            result.NormalizedOut);
    }

    [Fact]
    public async Task PrettyJsonIsIndented()
    {
        var result = await Cli.RunAsync(new[] { "report", "--format", "json", "--pretty" });

        Assert.Equal(0, result.ExitCode);

        using var document = JsonDocument.Parse(result.Out);
        Assert.Equal(2, document.RootElement.GetArrayLength());
        Assert.Contains("\n  {\n    \"name\": \"alpha\",\n    \"count\": 2\n  },", result.NormalizedOut);
    }

    [Fact]
    public async Task NoHeaderSuppressesTableHeader()
    {
        var result = await Cli.RunAsync(new[] { "report", "--no-header" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("alpha      2\nb         10\n", result.NormalizedOut);
    }

    [Fact]
    public async Task RecordsRenderPerFormat()
    {
        var text = await Cli.RunAsync(new[] { "status" });
        Assert.Equal(
            "name:    Ada\ncount:   2\nok:      true\nmissing:\n",
            text.NormalizedOut);

        var json = await Cli.RunAsync(new[] { "status", "--format", "json" });
        Assert.Equal(
            "{\"name\":\"Ada\",\"count\":2,\"ok\":true,\"missing\":null}\n",
            json.NormalizedOut);

        var table = await Cli.RunAsync(new[] { "status", "--format", "table" });
        Assert.Equal(
            "KEY      VALUE\nname     Ada\ncount    2\nok       true\nmissing\n",
            table.NormalizedOut);
    }

    [Fact]
    public async Task WriteJsonIsAlwaysJsonAndHonorsPretty()
    {
        var compact = await Cli.RunAsync(new[] { "nested" });

        Assert.Equal(0, compact.ExitCode);
        Assert.Equal("{\"ok\":true,\"items\":[1,2]}\n", compact.NormalizedOut);

        var pretty = await Cli.RunAsync(new[] { "nested", "--pretty" });

        Assert.Equal(
            "{\n  \"ok\": true,\n  \"items\": [\n    1,\n    2\n  ]\n}\n",
            pretty.NormalizedOut);
    }

    [Fact]
    public async Task VerboseWritesDiagnosticsToStandardError()
    {
        var quiet = await Cli.RunAsync(new[] { "traced" });

        Assert.Equal("done\n", quiet.NormalizedOut);
        Assert.Equal(string.Empty, quiet.Error);

        var verbose = await Cli.RunAsync(new[] { "traced", "--verbose" });

        Assert.Equal("done\n", verbose.NormalizedOut);
        Assert.Equal("trace: step\n", verbose.NormalizedError);

        var shortFlag = await Cli.RunAsync(new[] { "traced", "-v" });
        Assert.Equal("trace: step\n", shortFlag.NormalizedError);

        var silenced = await Cli.RunAsync(new[] { "traced", "--verbose", "--quiet" });
        Assert.Equal("done\n", silenced.NormalizedOut);
        Assert.Equal(string.Empty, silenced.Error);
    }

    [Fact]
    public async Task FieldsRequiresAValue()
    {
        var result = await Cli.RunAsync(new[] { "report", "--fields" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Option '--fields' requires a value.", result.NormalizedError);

        var inline = await Cli.RunAsync(new[] { "report", "--fields=" });

        Assert.Equal(2, inline.ExitCode);
        Assert.Contains("Option '--fields' requires a value.", inline.NormalizedError);
    }

    [Fact]
    public async Task FormatRejectsUnsupportedValuesWithNewHint()
    {
        var result = await Cli.RunAsync(new[] { "report", "--format", "yaml" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Unsupported output format 'yaml'.", result.NormalizedError);
        Assert.Contains("Use 'text', 'plain', 'json', 'ndjson', or 'table'.", result.NormalizedError);
    }
}
