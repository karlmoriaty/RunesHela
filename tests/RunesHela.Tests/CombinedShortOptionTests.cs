using RunesHela.Parsing;
using Xunit;

namespace RunesHela.Tests;

public sealed class CombinedShortOptionTests
{
    [Fact]
    public void ReadsCombinedFlagsAsSeparateTokens()
    {
        var tokens = Read(new[] { "-abc" }, string.Empty);

        Assert.Equal(new (string, bool, string?)[] { ("a", false, null), ("b", false, null), ("c", false, null) }, tokens);
    }

    [Fact]
    public void ValueShortOptionAtTheEndConsumesTheNextArgument()
    {
        var tokens = Read(new[] { "-abn", "Ada" }, "n");

        Assert.Equal(new (string, bool, string?)[] { ("a", false, null), ("b", false, null), ("n", true, "Ada") }, tokens);
        Assert.Equal("Ada", ReadValue(new[] { "-abn", "Ada" }, "n"));
    }

    [Fact]
    public void ValueShortOptionConsumesTheRestOfTheClusterAsAttachedValue()
    {
        Assert.Equal("Ada", ReadValue(new[] { "-abnAda" }, "n"));
        Assert.Equal("Ada", ReadValue(new[] { "-abn=Ada" }, "n"));
        Assert.Equal("Ada", ReadValue(new[] { "-nAda" }, "n"));
        Assert.Equal("2", ReadValue(new[] { "-n=2" }, "n"));
        Assert.Equal(string.Empty, ReadValue(new[] { "-n=" }, "n"));
    }

    [Fact]
    public void ValueShortOptionInTheMiddleConsumesTheRestAsValue()
    {
        var tokens = Read(new[] { "-anb" }, "n");

        Assert.Equal(new (string, bool, string?)[] { ("a", false, null), ("n", true, "b") }, tokens);
    }

    [Fact]
    public void ShortFlagCanCarryAnInlineBooleanValue()
    {
        var tokens = Read(new[] { "-ab=true" }, string.Empty);

        Assert.Equal(new (string, bool, string?)[] { ("a", false, null), ("b", true, "true") }, tokens);
    }

    [Fact]
    public void SingleShortOptionFormsKeepWorking()
    {
        Assert.Equal(new[] { ("n", true, "5") }, Read(new[] { "-n=5" }, "n"));
        Assert.Equal(new[] { ("n", true, "5") }, Read(new[] { "-n5" }, "n"));
        Assert.Equal(new (string, bool, string?)[] { ("n", false, null) }, Read(new[] { "-n" }, "n"));
    }

    [Fact]
    public void UnknownCharactersSurfaceAsIndividualShortOptions()
    {
        var tokens = Read(new[] { "-az" }, string.Empty);

        Assert.Equal(new (string, bool, string?)[] { ("a", false, null), ("z", false, null) }, tokens);
    }

    [Fact]
    public void NegativeNumbersAndTerminatorAreUnaffected()
    {
        var tokens = Read(new[] { "-12", "--", "-ab" }, string.Empty);

        Assert.Equal(new (string, bool, string?)[] { ("-12", false, "-12"), ("-ab", false, "-ab") }, tokens);
    }

    private static List<(string Name, bool HasValue, string? Value)> Read(string[] args, string valueShortNames)
    {
        var reader = new CommandLineReader(args, valueShortNames);
        var tokens = new List<(string, bool, string?)>();

        while (reader.TryRead(out var token))
        {
            if (token.Kind == CommandLineTokenKind.Terminator)
            {
                continue;
            }

            if (token.Kind == CommandLineTokenKind.Positional)
            {
                var text = token.Value.ToString();
                tokens.Add((text, false, text));
                continue;
            }

            var name = token.Name.ToString();
            tokens.Add((name, token.HasValue, token.HasValue ? token.Value.ToString() : null));

            if (!token.HasValue &&
                valueShortNames.Contains(name, StringComparison.Ordinal) &&
                reader.TryReadValue(out var value))
            {
                tokens[^1] = (name, true, value.ToString());
            }
        }

        return tokens;
    }

    private static string? ReadValue(string[] args, string valueShortNames)
    {
        var reader = new CommandLineReader(args, valueShortNames);
        string? last = null;

        while (reader.TryRead(out var token))
        {
            if (token.Kind != CommandLineTokenKind.Option)
            {
                continue;
            }

            var name = token.Name.ToString();

            if (token.HasValue)
            {
                last = token.Value.ToString();
            }
            else if (valueShortNames.Contains(name, StringComparison.Ordinal))
            {
                last = reader.TryReadValue(out var value) ? value.ToString() : null;
            }
        }

        return last;
    }
}
