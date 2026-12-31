using System.Text.Json;
using Xunit;

namespace RunesHela.Integration.Tests;

[Collection("console")]
public sealed class ResponseFileIntegrationTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "runeshela-cli-response-" + Guid.NewGuid().ToString("N"));

    public ResponseFileIntegrationTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task ExpandsResponseFileAtCliEntry()
    {
        var path = WriteFile("args.txt", "greet \"Ada Lovelace\" --count 2 --loud\n");

        var result = await Cli.RunAsync(new[] { "@" + path });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            "HELLO, ADA LOVELACE!\nHELLO, ADA LOVELACE!\n",
            result.NormalizedOut);
    }

    [Fact]
    public async Task ExpandsResponseFileBetweenArguments()
    {
        var path = WriteFile("args.txt", "--count 2");

        var result = await Cli.RunAsync(new[] { "greet", "@" + path, "--loud" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("HELLO, WORLD!\nHELLO, WORLD!\n", result.NormalizedOut);
    }

    [Fact]
    public async Task ExpandsNestedResponseFilesRelativeToTheContainingFile()
    {
        WriteFile("inner.txt", "--count 2");
        var outer = WriteFile("outer.txt", "greet @inner.txt --loud");

        var result = await Cli.RunAsync(new[] { "@" + outer });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("HELLO, WORLD!\nHELLO, WORLD!\n", result.NormalizedOut);
    }

    [Fact]
    public async Task DoubleAtPassesLiteralArgument()
    {
        var result = await Cli.RunAsync(new[] { "greet", "@@Ada" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("Hello, @Ada!\n", result.NormalizedOut);
    }

    [Fact]
    public async Task MissingResponseFileReturnsStructuredUsageError()
    {
        var missing = Path.Combine(_directory, "missing.txt");

        var text = await Cli.RunAsync(new[] { "@" + missing });

        Assert.Equal(2, text.ExitCode);
        Assert.Contains("Invalid response file.", text.NormalizedError);
        Assert.Contains("was not found", text.NormalizedError);

        var json = await Cli.RunAsync(new[] { "@" + missing, "--json" });

        Assert.Equal(2, json.ExitCode);
        Assert.Equal(string.Empty, json.Out.Trim());

        using var document = JsonDocument.Parse(json.Error);
        var error = document.RootElement.GetProperty("error");

        Assert.Equal("RHL_USAGE_RESPONSE_FILE", error.GetProperty("code").GetString());
        Assert.Equal(2, error.GetProperty("exitCode").GetInt32());
    }

    [Fact]
    public async Task UnterminatedQuoteReturnsUsageError()
    {
        var path = WriteFile("bad.txt", "greet \"Ada");

        var result = await Cli.RunAsync(new[] { "@" + path });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Unterminated quote in response file", result.NormalizedError);
    }

    private string WriteFile(string name, string content)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, content);
        return path;
    }
}
