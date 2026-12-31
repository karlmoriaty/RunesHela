using RunesHela;
using Xunit;

namespace RunesHela.Tests;

public sealed class ResponseFileTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "runeshela-response-" + Guid.NewGuid().ToString("N"));

    public ResponseFileTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void ReturnsSameArrayWhenNoResponseFilesArePresent()
    {
        var args = new[] { "greet", "--count", "2" };

        Assert.True(RunesHelaResponseFiles.TryExpand(args, out var expanded, out var error));
        Assert.Same(args, expanded);
        Assert.Null(error);
    }

    [Fact]
    public void ExpandsQuotedMultilineAndEscapedTokens()
    {
        var path = WriteFile(
            "args.txt",
            "greet \"Ada Lovelace\" --count 2\n--loud\n--name \"a\\\"b\" \"c\\\\d\" \"\"");

        Assert.True(RunesHelaResponseFiles.TryExpand(new[] { "@" + path }, out var expanded, out var error));
        Assert.Null(error);
        Assert.Equal(
            new[] { "greet", "Ada Lovelace", "--count", "2", "--loud", "--name", "a\"b", "c\\d", string.Empty },
            expanded);
    }

    [Fact]
    public void EscapesDoubleAtAndTreatsSingleAtAsLiteral()
    {
        Assert.True(RunesHelaResponseFiles.TryExpand(
            new[] { "@@literal", "@", "--flag" },
            out var expanded,
            out var error));

        Assert.Null(error);
        Assert.Equal(new[] { "@literal", "@", "--flag" }, expanded);
    }

    [Fact]
    public void ExpandsEmptyResponseFiles()
    {
        var empty = WriteFile("empty.txt", "   \n\t ");
        var path = WriteFile("args.txt", "--x @" + Path.GetFileName(empty) + " --y");

        Assert.True(RunesHelaResponseFiles.TryExpand(new[] { "@" + path }, out var expanded, out var error));
        Assert.Null(error);
        Assert.Equal(new[] { "--x", "--y" }, expanded);
    }

    [Fact]
    public void ResolvesNestedFilesRelativeToTheContainingFile()
    {
        WriteFile("inner.txt", "--count 2");
        var outer = WriteFile("outer.txt", "greet \"Ada\" @inner.txt");

        Assert.True(RunesHelaResponseFiles.TryExpand(new[] { "@" + outer }, out var expanded, out var error));
        Assert.Null(error);
        Assert.Equal(new[] { "greet", "Ada", "--count", "2" }, expanded);
    }

    [Fact]
    public void DetectsCircularReferences()
    {
        WriteFile("a.txt", "@b.txt");
        var b = WriteFile("b.txt", "@a.txt");

        Assert.False(RunesHelaResponseFiles.TryExpand(new[] { "@" + b }, out _, out var error));
        Assert.Contains("Circular response file reference", error);
    }

    [Fact]
    public void EnforcesTheDepthLimit()
    {
        WriteFile("f8.txt", "--x");

        for (var i = 7; i >= 0; i--)
        {
            WriteFile("f" + i + ".txt", "@f" + (i + 1) + ".txt");
        }

        var first = Path.Combine(_directory, "f0.txt");

        Assert.False(RunesHelaResponseFiles.TryExpand(new[] { "@" + first }, out _, out var error));
        Assert.Contains("maximum depth of 8", error);
    }

    [Fact]
    public void ReportsMissingFilesUnterminatedQuotesAndArgumentLimits()
    {
        var missing = Path.Combine(_directory, "missing.txt");
        Assert.False(RunesHelaResponseFiles.TryExpand(new[] { "@" + missing }, out _, out var missingError));
        Assert.Contains("was not found", missingError);

        var invalidQuote = WriteFile("quote.txt", "greet \"Ada");
        Assert.False(RunesHelaResponseFiles.TryExpand(new[] { "@" + invalidQuote }, out _, out var quoteError));
        Assert.Contains("Unterminated quote in response file", quoteError);

        var many = WriteFile("many.txt", string.Join(" ", Enumerable.Repeat("x", 10001)));
        Assert.False(RunesHelaResponseFiles.TryExpand(new[] { "@" + many }, out _, out var limitError));
        Assert.Contains("maximum of 10000 arguments", limitError);
    }

    private string WriteFile(string name, string content)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, content);
        return path;
    }
}
