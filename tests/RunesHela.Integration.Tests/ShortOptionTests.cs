using Xunit;

namespace RunesHela.Integration.Tests;

[Collection("console")]
public sealed class ShortOptionTests
{
    [Fact]
    public async Task CombinedFlagsWork()
    {
        var result = await Cli.RunAsync(new[] { "flags", "-ab" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("a=True;b=True;n=x\n", result.NormalizedOut);
    }

    [Fact]
    public async Task CombinedFlagsAndValueOptionWithSeparateValue()
    {
        var result = await Cli.RunAsync(new[] { "flags", "-abn", "Ada" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("a=True;b=True;n=Ada\n", result.NormalizedOut);
    }

    [Fact]
    public async Task CombinedFlagsWithAttachedValue()
    {
        var attached = await Cli.RunAsync(new[] { "flags", "-abnAda" });
        var equals = await Cli.RunAsync(new[] { "flags", "-abn=Ada" });

        Assert.Equal(0, attached.ExitCode);
        Assert.Equal("a=True;b=True;n=Ada\n", attached.NormalizedOut);
        Assert.Equal(0, equals.ExitCode);
        Assert.Equal("a=True;b=True;n=Ada\n", equals.NormalizedOut);
    }

    [Fact]
    public async Task ValueOptionInTheMiddleConsumesTheRestAsValue()
    {
        var result = await Cli.RunAsync(new[] { "flags", "-anb" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("a=True;b=False;n=b\n", result.NormalizedOut);
    }

    [Fact]
    public async Task UnknownShortOptionInClusterIsReported()
    {
        var result = await Cli.RunAsync(new[] { "flags", "-az" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Unknown option '--z'.", result.NormalizedError);
    }
}
