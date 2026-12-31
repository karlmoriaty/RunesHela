using System.Text.Json;
using Xunit;

namespace RunesHela.Integration.Tests;

[CollectionDefinition("console", DisableParallelization = true)]
public sealed class ConsoleCollection
{
}

[Collection("console")]
public sealed class CliBehaviorTests
{
    [Fact]
    public async Task BindsArgumentAndOptions()
    {
        var result = await Cli.RunAsync(new[] { "greet", "Ada", "--count", "2", "--loud" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("HELLO, ADA!\nHELLO, ADA!\n", result.NormalizedOut);
        Assert.Equal(string.Empty, result.Error);
    }

    [Fact]
    public async Task AppliesDefaultsWhenNothingIsSupplied()
    {
        var result = await Cli.RunAsync(new[] { "greet" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("Hello, world!\n", result.NormalizedOut);
    }

    [Fact]
    public async Task SupportsInlineShortAndCaseInsensitiveSyntax()
    {
        var result = await Cli.RunAsync(new[] { "greet", "-c=2", "--COUNT", "3", "--mode", "safe" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("Hello, world!\nHello, world!\nHello, world!\nmode=safe\n", result.NormalizedOut);
    }

    [Fact]
    public async Task SupportsRepeatedAndCommaSeparatedArrays()
    {
        var result = await Cli.RunAsync(new[] { "greet", "--tags", "a,b", "-t", "c" });

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("tags=a,b,c", result.NormalizedOut);
    }

    [Fact]
    public async Task SupportsParamArrayArguments()
    {
        var result = await Cli.RunAsync(new[] { "sum", "1", "2", "3" });
        Assert.Equal("sum=6\n", result.NormalizedOut);

        var negatives = await Cli.RunAsync(new[] { "sum", "-1", "-2" });
        Assert.Equal("sum=-3\n", negatives.NormalizedOut);
    }

    [Fact]
    public async Task SupportsTerminatorForOptionLikeArguments()
    {
        var result = await Cli.RunAsync(new[] { "greet", "--", "--count" });

        Assert.Equal("Hello, --count!\n", result.NormalizedOut);
    }

    [Fact]
    public async Task ReadsEnvironmentVariables()
    {
        var previous = Environment.GetEnvironmentVariable("RHL_GREET_COUNT");
        Environment.SetEnvironmentVariable("RHL_GREET_COUNT", "3");

        try
        {
            var result = await Cli.RunAsync(new[] { "greet" });
            Assert.Equal(3, result.NormalizedOut.Split("Hello, world!").Length - 1);
        }
        finally
        {
            Environment.SetEnvironmentVariable("RHL_GREET_COUNT", previous);
        }
    }

    [Fact]
    public async Task CommandLineOverridesEnvironmentVariables()
    {
        var previous = Environment.GetEnvironmentVariable("RHL_GREET_COUNT");
        Environment.SetEnvironmentVariable("RHL_GREET_COUNT", "4");

        try
        {
            var result = await Cli.RunAsync(new[] { "greet", "--count", "2" });
            Assert.Equal(2, result.NormalizedOut.Split("Hello, world!").Length - 1);
        }
        finally
        {
            Environment.SetEnvironmentVariable("RHL_GREET_COUNT", previous);
        }
    }

    [Fact]
    public async Task ReportsMissingRequiredOption()
    {
        var result = await Cli.RunAsync(new[] { "deploy" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Missing required option '--environment'.", result.NormalizedError);
        Assert.Equal(string.Empty, result.Out);
    }

    [Fact]
    public async Task BindsRequiredOptionAndArgument()
    {
        var result = await Cli.RunAsync(new[] { "deploy", "prod", "-e", "live" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("deploy prod -> live\n", result.NormalizedOut);
    }

    [Fact]
    public async Task ReportsMissingRequiredArgument()
    {
        var result = await Cli.RunAsync(new[] { "copy" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Missing required argument '<SOURCE>'.", result.NormalizedError);
    }

    [Fact]
    public async Task ReportsValidationFailure()
    {
        var result = await Cli.RunAsync(new[] { "greet", "--count", "9" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Validation failed for 'count'.", result.NormalizedError);
        Assert.Contains("must be between 1 and 5", result.NormalizedError);
    }

    [Fact]
    public async Task ReportsUnknownOption()
    {
        var result = await Cli.RunAsync(new[] { "greet", "--nope" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Unknown option '--nope'.", result.NormalizedError);
    }

    [Fact]
    public async Task ReportsUnknownCommand()
    {
        var result = await Cli.RunAsync(new[] { "bogus" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Unknown command 'bogus'.", result.NormalizedError);
        Assert.Contains("RunesHela.Integration.Tests --help", result.NormalizedError);
    }

    [Fact]
    public async Task ReportsUnknownSubcommand()
    {
        var result = await Cli.RunAsync(new[] { "parent", "bogus" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Unknown command 'parent bogus'.", result.NormalizedError);
    }

    [Fact]
    public async Task ReportsMissingOptionValue()
    {
        var result = await Cli.RunAsync(new[] { "greet", "--count" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Option '--count' requires a value.", result.NormalizedError);
    }

    [Fact]
    public async Task ReportsInvalidEnumValueWithCandidates()
    {
        var result = await Cli.RunAsync(new[] { "greet", "--mode", "turbo" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Invalid value 'turbo' for option '--mode'.", result.NormalizedError);
        Assert.Contains("one of: Fast, Safe", result.NormalizedError);
    }

    [Fact]
    public async Task SupportsCommandAliases()
    {
        var result = await Cli.RunAsync(new[] { "hi", "Ada" });

        Assert.Equal("Hello, Ada!\n", result.NormalizedOut);
    }

    [Fact]
    public async Task HelpListsArgumentsOptionsDefaultsAndExamples()
    {
        var result = await Cli.RunAsync(new[] { "greet", "--help" });

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Usage: RunesHela.Integration.Tests greet [<NAME>] [options]", result.NormalizedOut);
        Assert.Contains("Arguments:", result.NormalizedOut);
        Assert.Contains("[<NAME>]", result.NormalizedOut);
        Assert.Contains("--count <NUMBER>", result.NormalizedOut);
        Assert.Contains("[default: 1]", result.NormalizedOut);
        Assert.Contains("[env: RHL_GREET_COUNT]", result.NormalizedOut);
        Assert.Contains("[secret]", result.NormalizedOut);
        Assert.Contains("Examples:", result.NormalizedOut);
        Assert.Contains("Exit codes:", result.NormalizedOut);
        Assert.Equal(string.Empty, result.Error);
    }

    [Fact]
    public async Task NestedCommandHelpUsesFullPath()
    {
        var result = await Cli.RunAsync(new[] { "parent", "child", "leaf", "--help" });

        Assert.Equal(0, result.ExitCode);
        Assert.Contains(
            "Usage: RunesHela.Integration.Tests parent child leaf [options]",
            result.NormalizedOut);
        Assert.Contains("parent child leaf --value 3", result.NormalizedOut);
    }

    [Fact]
    public async Task JsonHelpExposesMachineReadableModel()
    {
        var result = await Cli.RunAsync(new[] { "greet", "--help", "--json" });

        Assert.Equal(0, result.ExitCode);

        using var document = JsonDocument.Parse(result.Out);
        var root = document.RootElement;

        Assert.Equal("1.0", root.GetProperty("schemaVersion").GetString());
        Assert.Equal("command", root.GetProperty("kind").GetString());
        Assert.Equal("greet", root.GetProperty("name").GetString());
        Assert.Equal("greet", root.GetProperty("path").GetString());

        var argument = root.GetProperty("arguments")[0];
        Assert.Equal("NAME", argument.GetProperty("name").GetString());
        Assert.Equal(0, argument.GetProperty("position").GetInt32());
        Assert.False(argument.GetProperty("required").GetBoolean());

        var count = FindOption(root, "count");
        Assert.Equal("NUMBER", count.GetProperty("valueName").GetString());
        Assert.True(count.GetProperty("hasDefault").GetBoolean());
        Assert.Equal(1, count.GetProperty("default").GetInt32());
        Assert.Equal("RHL_GREET_COUNT", count.GetProperty("env").GetString());

        var token = FindOption(root, "token");
        Assert.True(token.GetProperty("secret").GetBoolean());
        Assert.False(token.GetProperty("hasDefault").GetBoolean());
        Assert.Equal(JsonValueKind.Null, token.GetProperty("default").ValueKind);

        Assert.Equal(3, root.GetProperty("exitCodes").GetArrayLength());
    }

    [Fact]
    public async Task RootJsonHelpListsCommands()
    {
        var result = await Cli.RunAsync(new[] { "--help", "--json" });

        using var document = JsonDocument.Parse(result.Out);
        var root = document.RootElement;

        Assert.Equal("application", root.GetProperty("kind").GetString());
        Assert.Contains(
            root.GetProperty("commands").EnumerateArray(),
            static command => command.GetProperty("name").GetString() == "greet");
    }

    [Fact]
    public async Task JsonErrorsUseStableEnvelope()
    {
        var result = await Cli.RunAsync(new[] { "greet", "--nope", "--json" });

        Assert.Equal(2, result.ExitCode);

        using var document = JsonDocument.Parse(result.Error);
        var error = document.RootElement.GetProperty("error");

        Assert.False(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal("RHL_USAGE_UNKNOWN_OPTION", error.GetProperty("code").GetString());
        Assert.Equal(2, error.GetProperty("exitCode").GetInt32());
        Assert.Contains(
            error.GetProperty("nextSteps").EnumerateArray(),
            static step => step.GetString()!.Contains("--help", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SecretValuesAreRedacted()
    {
        var help = await Cli.RunAsync(new[] { "greet", "--help" });
        Assert.Contains("[secret]", help.NormalizedOut);

        var invalid = await Cli.RunAsync(new[] { "greet", "--token", "supersecret", "--count", "9" });
        Assert.Equal(2, invalid.ExitCode);
        Assert.DoesNotContain("supersecret", invalid.NormalizedError);

        var invalidSecret = await Cli.RunAsync(new[] { "greet", "--pin", "not-a-number" });
        Assert.Equal(2, invalidSecret.ExitCode);
        Assert.Contains("***", invalidSecret.NormalizedError);
        Assert.DoesNotContain("not-a-number", invalidSecret.NormalizedError);
    }

    [Fact]
    public async Task AnsiEscapesAreOnlyWrittenWhenEnabled()
    {
        var plain = await Cli.RunAsync(new[] { "greet", "--nope" });
        Assert.True(plain.Error.IndexOf('\u001b') < 0);

        var colored = await Cli.RunAsync(new[] { "greet", "--nope" }, ansi: true);
        Assert.Contains("\u001b[31mError:\u001b[0m", colored.Error);
    }

    [Fact]
    public async Task HelpNeverContainsAnsiEscapes()
    {
        var result = await Cli.RunAsync(new[] { "--help" }, ansi: true);

        Assert.True(result.Out.IndexOf('\u001b') < 0);
    }

    [Fact]
    public async Task PropagatesHandlerExitCodes()
    {
        var result = await Cli.RunAsync(new[] { "fail" });
        Assert.Equal(7, result.ExitCode);
    }

    [Fact]
    public async Task PropagatesAsyncHandlerExitCodes()
    {
        var result = await Cli.RunAsync(new[] { "count" });

        Assert.Equal(4, result.ExitCode);
        Assert.Equal("counted\n", result.NormalizedOut);
    }

    [Fact]
    public async Task ReportsCommandsWithoutHandlers()
    {
        var result = await Cli.RunAsync(new[] { "pending" });

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("is not implemented", result.NormalizedError);
    }

    [Fact]
    public async Task ResolvesConstructorDependencies()
    {
        var services = new SimpleServiceProvider();
        services.Add(typeof(IGreeter), new Greeter());

        var result = await Cli.RunAsync(new[] { "di" }, services);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("hi di\n", result.NormalizedOut);
    }

    [Fact]
    public async Task ReportsMissingServiceProvider()
    {
        var result = await Cli.RunAsync(new[] { "di" });

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("requires a service provider", result.NormalizedError);
    }

    [Fact]
    public async Task GlobalJsonFlagBeforeCommandStillProducesJsonHelp()
    {
        var result = await Cli.RunAsync(new[] { "--json", "--help" });

        using var document = JsonDocument.Parse(result.Out);
        Assert.Equal("application", document.RootElement.GetProperty("kind").GetString());
    }

    [Fact]
    public async Task FormatFlagAcceptsJsonAndRejectsUnknownValues()
    {
        var json = await Cli.RunAsync(new[] { "--format", "json", "--help" });
        Assert.Equal(0, json.ExitCode);
        using var document = JsonDocument.Parse(json.Out);
        Assert.Equal("application", document.RootElement.GetProperty("kind").GetString());

        var invalid = await Cli.RunAsync(new[] { "--format", "yaml", "greet" });

        Assert.Equal(2, invalid.ExitCode);
        Assert.Contains("Unsupported output format 'yaml'.", invalid.NormalizedError);
        Assert.Contains("Use 'text', 'plain', 'json', 'ndjson', or 'table'.", invalid.NormalizedError);
    }

    [Fact]
    public async Task SuggestsNearbyOptions()
    {
        var result = await Cli.RunAsync(new[] { "greet", "--countt", "2" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Did you mean '--count'?", result.NormalizedError);
    }

    [Fact]
    public async Task SuggestsNearbyCommands()
    {
        var result = await Cli.RunAsync(new[] { "greett" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Did you mean 'greet'?", result.NormalizedError);
    }

    [Fact]
    public async Task DescribeOutputsTheFullCommandTree()
    {
        var result = await Cli.RunAsync(new[] { "describe" });

        Assert.Equal(0, result.ExitCode);

        using var document = JsonDocument.Parse(result.Out);
        var root = document.RootElement;

        Assert.Equal("describe", root.GetProperty("kind").GetString());
        Assert.Equal("RunesHela.Integration.Tests", root.GetProperty("application").GetString());

        var greet = FindCommand(root.GetProperty("commands"), "greet");
        var count = FindOption(greet, "count");

        Assert.Equal(1, count.GetProperty("default").GetInt32());
        Assert.Equal("RHL_GREET_COUNT", count.GetProperty("env").GetString());

        var parent = FindCommand(root.GetProperty("commands"), "parent");
        var child = FindCommand(parent.GetProperty("commands"), "child");
        var leaf = FindCommand(child.GetProperty("commands"), "leaf");
        Assert.Equal("parent child leaf", leaf.GetProperty("path").GetString());
    }

    [Fact]
    public async Task DescribeMatchesHelpJsonOptions()
    {
        var help = await Cli.RunAsync(new[] { "greet", "--help", "--json" });
        var describe = await Cli.RunAsync(new[] { "describe" });

        using var helpDocument = JsonDocument.Parse(help.Out);
        using var describeDocument = JsonDocument.Parse(describe.Out);

        var helpNames = helpDocument.RootElement.GetProperty("options")
            .EnumerateArray()
            .Select(static option => option.GetProperty("name").GetString())
            .ToArray();

        var describeCommand = FindCommand(describeDocument.RootElement.GetProperty("commands"), "greet");
        var describeNames = describeCommand.GetProperty("options")
            .EnumerateArray()
            .Select(static option => option.GetProperty("name").GetString())
            .ToArray();

        Assert.Equal(helpNames, describeNames);
    }

    [Fact]
    public async Task DestructiveCommandRequiresConfirmationWhenNotInteractive()
    {
        var result = await Cli.RunAsync(new[] { "purge" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("requires confirmation", result.NormalizedError);
        Assert.Contains("--yes", result.NormalizedError);
        Assert.Equal(string.Empty, result.Out);
    }

    [Fact]
    public async Task DestructiveCommandRunsWithYes()
    {
        var result = await Cli.RunAsync(new[] { "purge", "cache", "--yes" });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("purged cache\n", result.NormalizedOut);
    }

    [Fact]
    public async Task DestructiveCommandRejectsNoInput()
    {
        var result = await Cli.RunAsync(new[] { "purge", "--no-input" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("requires confirmation", result.NormalizedError);
    }

    [Fact]
    public async Task DestructiveCommandPromptsWhenInteractive()
    {
        var declined = await Cli.RunAsync(new[] { "purge" }, input: "n\n", inputRedirected: false);
        Assert.Equal(2, declined.ExitCode);
        Assert.Contains("Continue? [y/N]", declined.NormalizedError);
        Assert.Contains("was not confirmed", declined.NormalizedError);

        var accepted = await Cli.RunAsync(new[] { "purge" }, input: "y\n", inputRedirected: false);
        Assert.Equal(0, accepted.ExitCode);
        Assert.Equal("purged all\n", accepted.NormalizedOut);
    }

    [Fact]
    public async Task FiltersRunInDeclarationOrder()
    {
        FilterLog.Clear();

        var result = await Cli.RunAsync(new[] { "filtered" });

        Assert.Equal(5, result.ExitCode);
        Assert.Equal(
            new[]
            {
                "outer:before:filtered",
                "inner:before:filtered",
                "handler",
                "inner:after:filtered",
                "outer:after:filtered",
            },
            FilterLog.Entries);
    }

    [Fact]
    public async Task UnhandledExceptionsMapToFailureExitCode()
    {
        var result = await Cli.RunAsync(new[] { "boom" });

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("An unexpected error occurred.", result.NormalizedError);
        Assert.Contains("boom", result.NormalizedError);
    }

    [Fact]
    public async Task AsyncUnhandledExceptionsMapToFailureExitCode()
    {
        var result = await Cli.RunAsync(new[] { "boom-async" });

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("An unexpected error occurred.", result.NormalizedError);
        Assert.Contains("async-boom", result.NormalizedError);
    }

    [Fact]
    public async Task BrokenPipeReturns141()
    {
        var exitCode = await Cli.RunWithOutputAsync(new[] { "--help" }, new ThrowingWriter());

        Assert.Equal(141, exitCode);
    }

    [Fact]
    public async Task CompletionScriptsCoverCommandsAndOptions()
    {
        var bash = await Cli.RunAsync(new[] { "completion", "bash" });
        Assert.Equal(0, bash.ExitCode);
        Assert.Contains("complete -F _RunesHela_RunesHela_Integration_Tests", bash.NormalizedOut);
        Assert.Contains("greet", bash.Out);
        Assert.Contains("--count", bash.Out);
        Assert.Contains("parent child leaf", bash.Out);

        var zsh = await Cli.RunAsync(new[] { "completion", "zsh" });
        Assert.Contains("#compdef RunesHela.Integration.Tests", zsh.NormalizedOut);

        var fish = await Cli.RunAsync(new[] { "completion", "fish" });
        Assert.Contains("complete -c RunesHela.Integration.Tests", fish.NormalizedOut);
        Assert.Contains("-l count", fish.Out);

        var pwsh = await Cli.RunAsync(new[] { "completion", "pwsh" });
        Assert.Contains("Register-ArgumentCompleter -Native", pwsh.NormalizedOut);
    }

    [Fact]
    public async Task UnknownCompletionShellFailsWithSuggestion()
    {
        var result = await Cli.RunAsync(new[] { "completion", "bas" });

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Unknown completion shell 'bas'.", result.NormalizedError);
        Assert.Contains("Did you mean 'bash'?", result.NormalizedError);
    }

    [Fact]
    public async Task DocsAndManAreGeneratedFromTheModel()
    {
        var docs = await Cli.RunAsync(new[] { "docs" });

        Assert.Equal(0, docs.ExitCode);
        Assert.Contains("## greet", docs.NormalizedOut);
        Assert.Contains("--count", docs.Out);
        Assert.Contains("RHL_GREET_COUNT", docs.Out);
        Assert.Contains("## parent child leaf", docs.NormalizedOut);

        var man = await Cli.RunAsync(new[] { "man" });

        Assert.Equal(0, man.ExitCode);
        Assert.Contains(".TH \"RUNESHELA.INTEGRATION.TESTS\"", man.NormalizedOut);
        Assert.Contains(".B greet", man.NormalizedOut);
    }

    [Fact]
    public async Task CompletionDocsAndDescribeStayConsistent()
    {
        var describe = await Cli.RunAsync(new[] { "describe" });
        var bash = await Cli.RunAsync(new[] { "completion", "bash" });
        var docs = await Cli.RunAsync(new[] { "docs" });

        using var document = JsonDocument.Parse(describe.Out);
        var greet = FindCommand(document.RootElement.GetProperty("commands"), "greet");

        foreach (var option in greet.GetProperty("options").EnumerateArray())
        {
            var name = option.GetProperty("name").GetString();

            if (name is "help" or "yes" or "no-input")
            {
                continue;
            }

            Assert.Contains("--" + name, bash.Out);
            Assert.Contains("--" + name, docs.Out);
        }

        foreach (var command in document.RootElement.GetProperty("commands").EnumerateArray())
        {
            var name = command.GetProperty("name").GetString()!;
            Assert.Contains(name, bash.Out);
            Assert.Contains("## " + name, docs.NormalizedOut);
        }
    }

    [Fact]
    public async Task DynamicCompletionReturnsCommandsOptionsAndSubcommands()
    {
        var root = await Cli.RunAsync(new[] { "__complete", "" });
        Assert.Contains("greet", root.Out);
        Assert.Contains("--version", root.Out);

        var prefix = await Cli.RunAsync(new[] { "__complete", "gre" });
        Assert.Contains("greet", prefix.Out);
        Assert.DoesNotContain("deploy", prefix.Out);

        var subcommands = await Cli.RunAsync(new[] { "__complete", "parent", "" });
        Assert.Contains("child", subcommands.Out);
        Assert.Contains("--help", subcommands.Out);

        var options = await Cli.RunAsync(new[] { "__complete", "greet", "--c" });
        Assert.Contains("--count", options.Out);
        Assert.DoesNotContain("--name", options.Out);
    }

    [Fact]
    public async Task ReadsConfigurationFileValues()
    {
        var path = CreateConfigFile("""
            {
              "greet": {
                "count": 2,
                "loud": true,
                "mode": "safe",
                "tags": ["a", "b"]
              }
            }
            """);

        try
        {
            var result = await Cli.RunAsync(new[] { "greet", "--config", path });

            Assert.Equal(0, result.ExitCode);
            Assert.Equal("HELLO, WORLD!\nHELLO, WORLD!\nmode=safe\ntags=a,b\n", result.NormalizedOut);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task CommandLineAndEnvironmentOverrideConfiguration()
    {
        var path = CreateConfigFile("""{ "greet": { "count": 4 } }""");
        var previous = Environment.GetEnvironmentVariable("RHL_GREET_COUNT");

        try
        {
            Environment.SetEnvironmentVariable("RHL_GREET_COUNT", null);

            var fromConfig = await Cli.RunAsync(new[] { "greet", "--config", path });
            Assert.Equal(4, fromConfig.NormalizedOut.Split("Hello, world!").Length - 1);

            Environment.SetEnvironmentVariable("RHL_GREET_COUNT", "2");
            var fromEnvironment = await Cli.RunAsync(new[] { "greet", "--config", path });
            Assert.Equal(2, fromEnvironment.NormalizedOut.Split("Hello, world!").Length - 1);

            var fromCommandLine = await Cli.RunAsync(new[] { "greet", "--config", path, "--count", "1" });
            Assert.Equal(1, fromCommandLine.NormalizedOut.Split("Hello, world!").Length - 1);
        }
        finally
        {
            Environment.SetEnvironmentVariable("RHL_GREET_COUNT", previous);
            File.Delete(path);
        }
    }

    [Fact]
    public async Task DiscoversConfigurationInCurrentDirectory()
    {
        var directory = CreateTemporaryDirectory();
        var previousDirectory = Directory.GetCurrentDirectory();
        var previousConfig = Environment.GetEnvironmentVariable("RHL_CONFIG");

        try
        {
            File.WriteAllText(Path.Combine(directory, "appsettings.json"), """{ "greet": { "count": 2 } }""");
            Environment.SetEnvironmentVariable("RHL_CONFIG", null);
            Directory.SetCurrentDirectory(directory);

            var result = await Cli.RunAsync(new[] { "greet" });
            Assert.Equal(2, result.NormalizedOut.Split("Hello, world!").Length - 1);
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Environment.SetEnvironmentVariable("RHL_CONFIG", previousConfig);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ReadsConfigurationPathFromEnvironment()
    {
        var path = CreateConfigFile("""{ "greet": { "count": 3 } }""");
        var previous = Environment.GetEnvironmentVariable("RHL_CONFIG");

        try
        {
            Environment.SetEnvironmentVariable("RHL_CONFIG", path);

            var result = await Cli.RunAsync(new[] { "greet" });
            Assert.Equal(3, result.NormalizedOut.Split("Hello, world!").Length - 1);
        }
        finally
        {
            Environment.SetEnvironmentVariable("RHL_CONFIG", previous);
            File.Delete(path);
        }
    }

    [Fact]
    public async Task MissingExplicitConfigurationFileReturnsConfigurationExitCode()
    {
        var path = Path.Combine(Path.GetTempPath(), "runeshela-missing-" + Guid.NewGuid().ToString("N") + ".json");
        var result = await Cli.RunAsync(new[] { "greet", "--config", path, "--json" });

        Assert.Equal(3, result.ExitCode);
        Assert.Equal(string.Empty, result.Out);

        using var document = JsonDocument.Parse(result.Error);
        var error = document.RootElement.GetProperty("error");

        Assert.Equal("RHL_CONFIG_NOT_FOUND", error.GetProperty("code").GetString());
        Assert.Equal(3, error.GetProperty("exitCode").GetInt32());
        Assert.Equal("greet", error.GetProperty("command").GetString());
    }

    [Fact]
    public async Task InvalidConfigurationFileIsReportedWithoutLeakingValues()
    {
        var path = CreateConfigFile("""{ "greet": { "token": "supersecret" """);
        var result = await Cli.RunAsync(new[] { "greet", "--config", path, "--json" });

        try
        {
            Assert.Equal(3, result.ExitCode);

            using var document = JsonDocument.Parse(result.Error);
            var error = document.RootElement.GetProperty("error");

            Assert.Equal("RHL_CONFIG_INVALID", error.GetProperty("code").GetString());
            Assert.DoesNotContain("supersecret", result.NormalizedError);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task InvalidConfigurationValueIsRedacted()
    {
        var path = CreateConfigFile("""{ "greet": { "pin": "not-a-number" } }""");
        var result = await Cli.RunAsync(new[] { "greet", "--config", path, "--json" });

        try
        {
            Assert.Equal(3, result.ExitCode);

            using var document = JsonDocument.Parse(result.Error);
            var error = document.RootElement.GetProperty("error");

            Assert.Equal("RHL_CONFIG_INVALID_VALUE", error.GetProperty("code").GetString());
            Assert.Contains("greet.pin", error.GetProperty("message").GetString());
            Assert.DoesNotContain("not-a-number", result.NormalizedError);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ConfigurationUsesNestedDotPaths()
    {
        var path = CreateConfigFile("""{ "parent": { "child": { "leaf": { "value": 9 } } } }""");

        try
        {
            var result = await Cli.RunAsync(new[] { "parent", "child", "leaf", "--config", path });
            Assert.Equal("leaf=9\n", result.NormalizedOut);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task EnvironmentPrefixConventionBindsValues()
    {
        const string name = "RUNESHELA_INTEGRATION_TESTS_GREET_LOUD";
        var previous = Environment.GetEnvironmentVariable(name);

        try
        {
            Environment.SetEnvironmentVariable(name, "yes");

            var enabled = await Cli.RunAsync(new[] { "greet" });
            Assert.Equal("HELLO, WORLD!\n", enabled.NormalizedOut);

            Environment.SetEnvironmentVariable(name, "maybe");

            var invalid = await Cli.RunAsync(new[] { "greet" });
            Assert.Equal(2, invalid.ExitCode);
            Assert.Contains("Invalid value 'maybe' for option '--loud'.", invalid.NormalizedError);
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, previous);
        }
    }

    [Fact]
    public async Task ConfigurationAcceptsScalarArrays()
    {
        var path = CreateConfigFile("""{ "greet": { "tags": "x,y" } }""");

        try
        {
            var result = await Cli.RunAsync(new[] { "greet", "--config", path });
            Assert.Contains("tags=x,y", result.NormalizedOut);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task SchemaMatchesDescribeConfigurationKeys()
    {
        var schema = await Cli.RunAsync(new[] { "schema" });
        var schemaWithFlag = await Cli.RunAsync(new[] { "schema", "--config" });
        var describe = await Cli.RunAsync(new[] { "describe" });

        Assert.Equal(0, schema.ExitCode);
        Assert.Equal(schema.NormalizedOut, schemaWithFlag.NormalizedOut);

        using var schemaDocument = JsonDocument.Parse(schema.Out);
        using var describeDocument = JsonDocument.Parse(describe.Out);

        Assert.Equal("config", schemaDocument.RootElement.GetProperty("kind").GetString());
        Assert.Equal("1.0", schemaDocument.RootElement.GetProperty("schemaVersion").GetString());

        var schemaKeys = new List<string>();
        CollectSchemaKeys(schemaDocument.RootElement.GetProperty("properties"), string.Empty, schemaKeys);

        var describeKeys = new List<string>();
        CollectDescribeKeys(describeDocument.RootElement.GetProperty("commands"), describeKeys);

        schemaKeys.Sort(StringComparer.Ordinal);
        describeKeys.Sort(StringComparer.Ordinal);
        Assert.Equal(describeKeys, schemaKeys);

        var greet = schemaDocument.RootElement.GetProperty("properties").GetProperty("greet").GetProperty("properties");
        Assert.Equal("integer", greet.GetProperty("count").GetProperty("type").GetString());
        Assert.Equal(1, greet.GetProperty("count").GetProperty("default").GetInt32());
        Assert.Equal("boolean", greet.GetProperty("loud").GetProperty("type").GetString());
        Assert.Contains(
            greet.GetProperty("mode").GetProperty("enum").EnumerateArray(),
            static value => value.GetString() == "Safe");
    }

    [Fact]
    public async Task HelpListsConfigurationOption()
    {
        var result = await Cli.RunAsync(new[] { "greet", "--help" });

        Assert.Contains("--config <PATH>", result.NormalizedOut);
        Assert.Contains("Config", (await Cli.RunAsync(new[] { "docs" })).NormalizedOut);
    }

    [Fact]
    public async Task McpManifestMatchesDescribeModel()
    {
        var manifest = await Cli.RunAsync(new[] { "mcp", "--manifest" });
        var describe = await Cli.RunAsync(new[] { "describe" });

        Assert.Equal(0, manifest.ExitCode);

        using var manifestDocument = JsonDocument.Parse(manifest.Out);
        using var describeDocument = JsonDocument.Parse(describe.Out);

        Assert.Equal("mcp", manifestDocument.RootElement.GetProperty("kind").GetString());

        var tools = manifestDocument.RootElement.GetProperty("tools").EnumerateArray().ToArray();
        var names = tools.Select(static tool => tool.GetProperty("name").GetString()).ToArray();

        Assert.Contains("greet", names);
        Assert.Contains("deploy", names);
        Assert.Contains("parent_child_leaf", names);
        Assert.DoesNotContain("pending", names);
        Assert.Contains(
            describeDocument.RootElement.GetProperty("commands").EnumerateArray(),
            static command => command.GetProperty("name").GetString() == "greet");

        var greet = FindTool(tools, "greet");
        var properties = greet.GetProperty("inputSchema").GetProperty("properties");

        Assert.Equal(0, properties.GetProperty("name").GetProperty("x-runeshela-position").GetInt32());
        Assert.Equal("count", properties.GetProperty("count").GetProperty("x-runeshela-option").GetString());
        Assert.Equal("integer", properties.GetProperty("count").GetProperty("type").GetString());
        Assert.Equal(1, properties.GetProperty("count").GetProperty("default").GetInt32());
        Assert.Equal("array", properties.GetProperty("tags").GetProperty("type").GetString());
        Assert.Equal("boolean", properties.GetProperty("loud").GetProperty("type").GetString());

        var deploy = FindTool(tools, "deploy");
        var required = deploy.GetProperty("inputSchema").GetProperty("required")
            .EnumerateArray()
            .Select(static value => value.GetString())
            .ToArray();

        Assert.Equal(new[] { "environment" }, required);

        var purge = FindTool(tools, "purge");

        Assert.True(purge.GetProperty("annotations").GetProperty("destructiveHint").GetBoolean());
        Assert.False(purge.GetProperty("annotations").GetProperty("idempotentHint").GetBoolean());
        Assert.False(greet.GetProperty("annotations").GetProperty("destructiveHint").GetBoolean());
        Assert.True(greet.GetProperty("annotations").GetProperty("idempotentHint").GetBoolean());
    }

    [Fact]
    public async Task McpStdioHandlesInitializeListAndCall()
    {
        var lines = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}""",
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
            """{"jsonrpc":"2.0","id":2,"method":"tools/list"}""",
            """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"greet","arguments":{"name":"Ada","count":2}}}""");

        Assert.Equal(3, lines.Length);

        using var initialize = JsonDocument.Parse(lines[0]);
        Assert.Equal(
            "2025-06-18",
            initialize.RootElement.GetProperty("result").GetProperty("protocolVersion").GetString());

        using var list = JsonDocument.Parse(lines[1]);
        Assert.Contains(
            list.RootElement.GetProperty("result").GetProperty("tools").EnumerateArray(),
            static tool => tool.GetProperty("name").GetString() == "greet");

        using var call = JsonDocument.Parse(lines[2]);
        var result = call.RootElement.GetProperty("result");

        Assert.False(result.GetProperty("isError").GetBoolean());

        var text = result.GetProperty("content")[0].GetProperty("text").GetString()!.Replace("\r\n", "\n");
        Assert.Equal("Hello, Ada!\nHello, Ada!\n", text);
        Assert.Equal(0, result.GetProperty("structuredContent").GetProperty("exitCode").GetInt32());
    }

    [Fact]
    public async Task McpStdioEnforcesDestructiveConfirmation()
    {
        var rejected = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"purge","arguments":{"target":"cache"}}}""");

        using var rejectedDocument = JsonDocument.Parse(rejected[0]);
        var rejectedResult = rejectedDocument.RootElement.GetProperty("result");

        Assert.True(rejectedResult.GetProperty("isError").GetBoolean());
        Assert.Contains("requires confirmation", rejectedResult.GetProperty("content")[0].GetProperty("text").GetString());
        Assert.Equal(2, rejectedResult.GetProperty("structuredContent").GetProperty("exitCode").GetInt32());

        var accepted = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"purge","arguments":{"target":"cache","yes":true}}}""");

        using var acceptedDocument = JsonDocument.Parse(accepted[0]);
        var acceptedResult = acceptedDocument.RootElement.GetProperty("result");

        Assert.False(acceptedResult.GetProperty("isError").GetBoolean());
        Assert.Contains("purged cache", acceptedResult.GetProperty("content")[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task McpStdioMapsCliErrorsAndProtocolErrors()
    {
        var lines = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"deploy","arguments":{}}}""",
            """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"nope","arguments":{}}}""",
            """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"greet","arguments":{"nope":1}}}""",
            """{"jsonrpc":"2.0","id":4,"method":"unknown"}""",
            """not-json""");

        Assert.Equal(5, lines.Length);

        var responses = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        foreach (var line in lines)
        {
            using var document = JsonDocument.Parse(line);
            var key = document.RootElement.TryGetProperty("id", out var id)
                && id.ValueKind == JsonValueKind.Number
                ? id.GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture)
                : "null";
            responses[key] = document.RootElement.Clone();
        }

        var missingResult = responses["1"].GetProperty("result");

        Assert.True(missingResult.GetProperty("isError").GetBoolean());
        Assert.Contains("Missing required option '--environment'.", missingResult.GetProperty("content")[0].GetProperty("text").GetString());
        Assert.Equal(2, missingResult.GetProperty("structuredContent").GetProperty("exitCode").GetInt32());

        Assert.Equal(-32602, responses["2"].GetProperty("error").GetProperty("code").GetInt32());
        Assert.Equal(-32602, responses["3"].GetProperty("error").GetProperty("code").GetInt32());
        Assert.Equal(-32601, responses["4"].GetProperty("error").GetProperty("code").GetInt32());
        Assert.Equal(-32700, responses["null"].GetProperty("error").GetProperty("code").GetInt32());
    }

    private static async Task<string[]> RunMcpAsync(params string[] messages)
    {
        var input = string.Join("\n", messages) + "\n";
        var result = await Cli.RunAsync(new[] { "mcp", "--stdio" }, input: input);

        Assert.Equal(0, result.ExitCode);
        return result.NormalizedOut.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    private static JsonElement FindTool(IEnumerable<JsonElement> tools, string name)
    {
        foreach (var tool in tools)
        {
            if (tool.GetProperty("name").GetString() == name)
            {
                return tool;
            }
        }

        throw new InvalidOperationException("Tool '" + name + "' was not found.");
    }

    private static string CreateConfigFile(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), "runeshela-config-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, json);
        return path;
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "runeshela-config-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void CollectSchemaKeys(JsonElement properties, string prefix, List<string> keys)
    {
        foreach (var property in properties.EnumerateObject())
        {
            var key = prefix.Length == 0 ? property.Name : prefix + "." + property.Name;

            if (property.Value.TryGetProperty("type", out var type) && type.GetString() == "object")
            {
                CollectSchemaKeys(property.Value.GetProperty("properties"), key, keys);
                continue;
            }

            keys.Add(key);
        }
    }

    private static void CollectDescribeKeys(JsonElement commands, List<string> keys)
    {
        foreach (var command in commands.EnumerateArray())
        {
            foreach (var option in command.GetProperty("options").EnumerateArray())
            {
                if (option.TryGetProperty("configKey", out var key) && key.ValueKind == JsonValueKind.String)
                {
                    keys.Add(key.GetString()!);
                }
            }

            CollectDescribeKeys(command.GetProperty("commands"), keys);
        }
    }

    private static JsonElement FindCommand(JsonElement commands, string name)
    {
        foreach (var command in commands.EnumerateArray())
        {
            if (command.GetProperty("name").GetString() == name)
            {
                return command;
            }
        }

        throw new InvalidOperationException("Command '" + name + "' was not found.");
    }

    private static JsonElement FindOption(JsonElement root, string name)
    {
        foreach (var option in root.GetProperty("options").EnumerateArray())
        {
            if (option.GetProperty("name").GetString() == name)
            {
                return option;
            }
        }

        throw new InvalidOperationException("Option '" + name + "' was not found.");
    }

    private sealed class Greeter : IGreeter
    {
        public string Greet(string name)
        {
            return "hi " + name;
        }
    }
}
