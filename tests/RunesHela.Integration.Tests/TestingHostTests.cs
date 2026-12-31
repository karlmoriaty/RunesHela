using RunesHela.Testing;
using Xunit;

namespace RunesHela.Integration.Tests;

[Collection("console")]
public sealed class TestingHostTests
{
    [Fact]
    public async Task RunsCommandAndCapturesOutput()
    {
        var result = await RunesHelaTestHost.RunAsync(new[] { "greet", "Ada", "--count", "2", "--loud" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("HELLO, ADA!\nHELLO, ADA!\n", result.NormalizedStdout);
        Assert.Equal(string.Empty, result.NormalizedStderr);
    }

    [Fact]
    public void CapturesStructuredErrors()
    {
        var text = RunesHelaTestHost.Run(new[] { "greet", "--nope" });

        Assert.Equal(2, text.ExitCode);
        Assert.Contains("Unknown option '--nope'.", text.NormalizedStderr);
        Assert.Equal(string.Empty, text.Stdout.Trim());

        var json = RunesHelaTestHost.Run(new[] { "greet", "--nope", "--json" });

        Assert.Equal(2, json.ExitCode);
        Assert.Contains("\"code\":\"RHL_USAGE_UNKNOWN_OPTION\"", json.Stderr);
    }

    [Fact]
    public async Task SupportsInteractiveInput()
    {
        var declined = await RunesHelaTestHost.RunAsync(
            new[] { "purge" },
            new RunesHelaTestOptions { Input = "n\n", InputRedirected = false });

        Assert.Equal(2, declined.ExitCode);
        Assert.Contains("Continue? [y/N]", declined.NormalizedStderr);

        var accepted = await RunesHelaTestHost.RunAsync(
            new[] { "purge" },
            new RunesHelaTestOptions { Input = "y\n", InputRedirected = false });

        Assert.Equal(0, accepted.ExitCode);
        Assert.Equal("purged all\n", accepted.NormalizedStdout);
    }

    [Fact]
    public async Task ResolvesServicesFromTestContainer()
    {
        var services = new RunesHelaTestServices().Add<IGreeter>(new TestingGreeter());
        var result = await RunesHelaTestHost.RunAsync(
            new[] { "di" },
            new RunesHelaTestOptions { Services = services });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("hi di\n", result.NormalizedStdout);
    }

    [Fact]
    public void CapturesRunsWithResponseFilesAndAnsi()
    {
        var colored = RunesHelaTestHost.Run(
            new[] { "greet", "--nope" },
            new RunesHelaTestOptions { Ansi = true });

        Assert.Contains("\u001b[31mError:\u001b[0m", colored.Stderr);
    }

    private sealed class TestingGreeter : IGreeter
    {
        public string Greet(string name)
        {
            return "hi " + name;
        }
    }
}
