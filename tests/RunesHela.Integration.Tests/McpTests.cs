using System.Text.Json;
using Xunit;

namespace RunesHela.Integration.Tests;

[Collection("console")]
public sealed class McpTests
{
    [Fact]
    public async Task InitializeNegotiatesSupportedProtocolVersions()
    {
        var lines = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05"}}""",
            """{"jsonrpc":"2.0","id":2,"method":"initialize","params":{"protocolVersion":"2099-01-01"}}""",
            """{"jsonrpc":"2.0","id":3,"method":"initialize"}""");

        Assert.Equal(3, lines.Length);

        var responses = ParseResponses(lines);

        Assert.Equal("2024-11-05", responses["1"].GetProperty("result").GetProperty("protocolVersion").GetString());
        Assert.Equal("2025-06-18", responses["2"].GetProperty("result").GetProperty("protocolVersion").GetString());
        Assert.Equal("2025-06-18", responses["3"].GetProperty("result").GetProperty("protocolVersion").GetString());

        var capabilities = responses["1"].GetProperty("result").GetProperty("capabilities");
        Assert.True(capabilities.TryGetProperty("tools", out _));
        Assert.True(capabilities.TryGetProperty("resources", out _));
        Assert.True(capabilities.TryGetProperty("prompts", out _));
    }

    [Fact]
    public async Task PromptsExposeCommandHelpAndAcceptRequestArgument()
    {
        var lines = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"prompts/list"}""",
            """{"jsonrpc":"2.0","id":2,"method":"prompts/get","params":{"name":"greet","arguments":{"request":"say hello twice"}}}""",
            """{"jsonrpc":"2.0","id":3,"method":"prompts/get","params":{"name":"greet"}}""",
            """{"jsonrpc":"2.0","id":4,"method":"prompts/get","params":{"name":"nope"}}""",
            """{"jsonrpc":"2.0","id":5,"method":"prompts/get","params":{"name":"greet","arguments":{"request":1}}}""",
            """{"jsonrpc":"2.0","id":6,"method":"prompts/get","params":{}}""");

        Assert.Equal(6, lines.Length);

        var responses = ParseResponses(lines);
        var prompts = responses["1"].GetProperty("result").GetProperty("prompts").EnumerateArray().ToArray();
        var greet = prompts.First(static prompt => prompt.GetProperty("name").GetString() == "greet");

        Assert.Equal("greet", greet.GetProperty("title").GetString());
        Assert.Equal("Greets a person.", greet.GetProperty("description").GetString());

        var argument = greet.GetProperty("arguments")[0];
        Assert.Equal("request", argument.GetProperty("name").GetString());
        Assert.False(argument.GetProperty("required").GetBoolean());

        var withRequest = responses["2"].GetProperty("result");
        Assert.Equal("Greets a person.", withRequest.GetProperty("description").GetString());

        var message = withRequest.GetProperty("messages")[0];
        Assert.Equal("user", message.GetProperty("role").GetString());
        Assert.Equal("text", message.GetProperty("content").GetProperty("type").GetString());

        var text = message.GetProperty("content").GetProperty("text").GetString()!;
        Assert.Contains("Usage: RunesHela.Integration.Tests greet", text);
        Assert.Contains("When ready, call the `greet` MCP tool", text);
        Assert.Contains("User request: say hello twice", text);

        var withoutRequest = responses["3"]
            .GetProperty("result")
            .GetProperty("messages")[0]
            .GetProperty("content")
            .GetProperty("text")
            .GetString()!;
        Assert.DoesNotContain("User request:", withoutRequest);

        Assert.Equal(-32602, responses["4"].GetProperty("error").GetProperty("code").GetInt32());
        Assert.Equal(-32602, responses["5"].GetProperty("error").GetProperty("code").GetInt32());
        Assert.Equal(-32602, responses["6"].GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task LoggingNotificationsRequireSetLevel()
    {
        var withoutLevel = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"greet","arguments":{}}}""");

        Assert.DoesNotContain(
            ParseMessages(withoutLevel),
            static message => message.TryGetProperty("method", out var method)
                && method.GetString() == "notifications/message");

        var withLevel = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"logging/setLevel","params":{"level":"info"}}""",
            """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"greet","arguments":{}}}""");

        var logs = ParseMessages(withLevel)
            .Where(static message => message.TryGetProperty("method", out var method)
                && method.GetString() == "notifications/message")
            .ToArray();

        Assert.Equal(2, logs.Length);

        foreach (var log in logs)
        {
            var parameters = log.GetProperty("params");
            Assert.Equal("info", parameters.GetProperty("level").GetString());
            Assert.Equal("runeshela", parameters.GetProperty("logger").GetString());
        }

        Assert.Contains(
            logs,
            static log => log.GetProperty("params").GetProperty("data").GetString()!.Contains("tools/call greet started"));
        Assert.Contains(
            logs,
            static log => log.GetProperty("params").GetProperty("data").GetString()!.Contains("tools/call greet completed with exit code 0"));

        var invalid = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"logging/setLevel","params":{"level":"bogus"}}""");

        Assert.Equal(-32602, ParseResponses(invalid)["1"].GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task ProgressNotificationsFollowProgressToken()
    {
        var lines = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"greet","arguments":{"name":"Ada"},"_meta":{"progressToken":"tok-1"}}}""");

        var progress = ParseMessages(lines)
            .Where(static message => message.TryGetProperty("method", out var method)
                && method.GetString() == "notifications/progress")
            .ToArray();

        Assert.Equal(2, progress.Length);
        Assert.Equal("tok-1", progress[0].GetProperty("params").GetProperty("progressToken").GetString());
        Assert.Equal(0, progress[0].GetProperty("params").GetProperty("progress").GetInt32());
        Assert.Equal(1, progress[0].GetProperty("params").GetProperty("total").GetInt32());
        Assert.Contains("started greet", progress[0].GetProperty("params").GetProperty("message").GetString());
        Assert.Equal("tok-1", progress[1].GetProperty("params").GetProperty("progressToken").GetString());
        Assert.Equal(1, progress[1].GetProperty("params").GetProperty("progress").GetInt32());
        Assert.Equal(1, progress[1].GetProperty("params").GetProperty("total").GetInt32());
        Assert.Contains("completed greet with exit code 0", progress[1].GetProperty("params").GetProperty("message").GetString());

        var withoutToken = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"greet","arguments":{"name":"Ada"}}}""");

        Assert.DoesNotContain(
            ParseMessages(withoutToken),
            static message => message.TryGetProperty("method", out var method)
                && method.GetString() == "notifications/progress");
    }

    [Fact]
    public async Task ListChangedNotificationsBroadcastToStdio()
    {
        var lines = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"notify","arguments":{}}}""");

        var methods = ParseMessages(lines)
            .Where(static message => message.TryGetProperty("method", out _))
            .Select(static message => message.GetProperty("method").GetString())
            .ToArray();

        Assert.Contains("notifications/tools/list_changed", methods);
        Assert.Contains("notifications/resources/list_changed", methods);
        Assert.Contains("notifications/prompts/list_changed", methods);

        var response = ParseResponses(lines)["1"];
        Assert.False(response.GetProperty("result").GetProperty("isError").GetBoolean());
    }

    [Fact]
    public async Task ResourceSubscriptionsFilterUpdates()
    {
        var subscribed = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"resources/subscribe","params":{"uri":"runeshela://describe"}}""",
            """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"notify","arguments":{}}}""");

        var updated = ParseMessages(subscribed)
            .Where(static message => message.TryGetProperty("method", out var method)
                && method.GetString() == "notifications/resources/updated")
            .Select(static message => message.GetProperty("params").GetProperty("uri").GetString())
            .ToArray();

        Assert.Contains("runeshela://describe", updated);
        Assert.DoesNotContain("runeshela://docs", updated);
        Assert.True(ParseResponses(subscribed)["1"].TryGetProperty("result", out _));

        var unsubscribed = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"resources/subscribe","params":{"uri":"runeshela://describe"}}""",
            """{"jsonrpc":"2.0","id":2,"method":"resources/unsubscribe","params":{"uri":"runeshela://describe"}}""",
            """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"notify","arguments":{}}}""");

        Assert.DoesNotContain(
            ParseMessages(unsubscribed),
            static message => message.TryGetProperty("method", out var method)
                && method.GetString() == "notifications/resources/updated");

        var unknown = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"resources/subscribe","params":{"uri":"runeshela://missing"}}""");

        Assert.Equal(-32002, ParseResponses(unknown)["1"].GetProperty("error").GetProperty("code").GetInt32());

        var missing = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"resources/subscribe","params":{}}""");

        Assert.Equal(-32602, ParseResponses(missing)["1"].GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task CustomLogAndProgressApis()
    {
        var logged = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"logging/setLevel","params":{"level":"info"}}""",
            """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"log","arguments":{}}}""");

        var logs = ParseMessages(logged)
            .Where(static message => message.TryGetProperty("method", out var method)
                && method.GetString() == "notifications/message")
            .ToArray();

        Assert.Contains(
            logs,
            static log => log.GetProperty("params").GetProperty("data").GetString() == "custom info log"
                && log.GetProperty("params").GetProperty("level").GetString() == "info"
                && log.GetProperty("params").GetProperty("logger").GetString() == "runeshela");
        Assert.Contains(
            logs,
            static log => log.GetProperty("params").GetProperty("data").GetString() == "custom warning log"
                && log.GetProperty("params").GetProperty("level").GetString() == "warning"
                && log.GetProperty("params").GetProperty("logger").GetString() == "custom-logger");
        Assert.DoesNotContain(
            logs,
            static log => log.GetProperty("params").GetProperty("data").GetString() == "custom debug log");

        var progressed = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"progress","arguments":{},"_meta":{"progressToken":"custom-1"}}}""");

        var progress = ParseMessages(progressed)
            .Where(static message => message.TryGetProperty("method", out var method)
                && method.GetString() == "notifications/progress")
            .ToArray();

        Assert.Equal(4, progress.Length);

        var pairs = progress
            .Select(static message => (
                message.GetProperty("params").GetProperty("progress").GetInt32(),
                message.GetProperty("params").GetProperty("total").GetInt32()))
            .ToArray();

        Assert.Equal(new[] { (0, 1), (1, 3), (2, 3), (3, 3) }, pairs);
        Assert.Equal("step 1", progress[1].GetProperty("params").GetProperty("message").GetString());
        Assert.False(progress[3].GetProperty("params").TryGetProperty("message", out _));

        var outsideLog = await Cli.RunAsync(new[] { "log" });
        Assert.Equal(0, outsideLog.ExitCode);

        var outsideProgress = await Cli.RunAsync(new[] { "progress" });
        Assert.Equal(0, outsideProgress.ExitCode);
    }

    [Fact]
    public async Task ToolsListIncludesOutputSchemaAndAnnotations()
    {
        var lines = await RunMcpAsync("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""");

        Assert.Single(lines);

        using var document = JsonDocument.Parse(lines[0]);
        var tools = document.RootElement.GetProperty("result").GetProperty("tools").EnumerateArray().ToArray();
        var greet = tools.First(static tool => tool.GetProperty("name").GetString() == "greet");

        var outputSchema = greet.GetProperty("outputSchema");
        Assert.Equal("object", outputSchema.GetProperty("type").GetString());
        Assert.Equal("integer", outputSchema.GetProperty("properties").GetProperty("exitCode").GetProperty("type").GetString());
        Assert.Contains("exitCode", outputSchema.GetProperty("required").EnumerateArray().Select(static value => value.GetString()));
        Assert.Equal("greet", greet.GetProperty("annotations").GetProperty("title").GetString());
    }

    [Fact]
    public async Task ResourcesExposeGeneratedArtifacts()
    {
        var lines = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"resources/list"}""",
            """{"jsonrpc":"2.0","id":2,"method":"resources/read","params":{"uri":"runeshela://describe"}}""",
            """{"jsonrpc":"2.0","id":3,"method":"resources/read","params":{"uri":"runeshela://docs"}}""",
            """{"jsonrpc":"2.0","id":4,"method":"resources/read","params":{"uri":"runeshela://schema"}}""",
            """{"jsonrpc":"2.0","id":5,"method":"resources/read","params":{"uri":"runeshela://help"}}""",
            """{"jsonrpc":"2.0","id":6,"method":"resources/read","params":{"uri":"runeshela://missing"}}""",
            """{"jsonrpc":"2.0","id":7,"method":"resources/read","params":{}}""");

        Assert.Equal(7, lines.Length);

        var responses = ParseResponses(lines);
        var resources = responses["1"].GetProperty("result").GetProperty("resources").EnumerateArray().ToArray();

        Assert.Equal(4, resources.Length);
        Assert.Contains(resources, static resource => resource.GetProperty("uri").GetString() == "runeshela://describe");
        Assert.Contains(resources, static resource => resource.GetProperty("uri").GetString() == "runeshela://docs");
        Assert.Contains(resources, static resource => resource.GetProperty("uri").GetString() == "runeshela://schema");
        Assert.Contains(resources, static resource => resource.GetProperty("uri").GetString() == "runeshela://help");

        var describe = ReadResourceText(responses["2"]);
        using (var document = JsonDocument.Parse(describe))
        {
            Assert.Equal("describe", document.RootElement.GetProperty("kind").GetString());
        }

        Assert.Contains("## greet", ReadResourceText(responses["3"]));
        Assert.Contains("\"kind\":\"config\"", ReadResourceText(responses["4"]));
        Assert.Contains("Usage: RunesHela.Integration.Tests", ReadResourceText(responses["5"]));

        Assert.Equal(-32002, responses["6"].GetProperty("error").GetProperty("code").GetInt32());
        Assert.Equal(-32602, responses["7"].GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task ConcurrentToolCallsRunInParallelAndIsolateOutput()
    {
        ParallelState.Reset();

        var lines = await RunMcpAsync(
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"parallel","arguments":{"value":"one"}}}""",
            """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"parallel","arguments":{"value":"two"}}}""");

        Assert.Equal(2, lines.Length);
        Assert.Equal(2, ParallelState.MaxActive);

        var responses = ParseResponses(lines);
        var one = responses["1"].GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        var two = responses["2"].GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;

        Assert.Contains("begin=one", one);
        Assert.Contains("end=one", one);
        Assert.DoesNotContain("two", one);
        Assert.Contains("begin=two", two);
        Assert.Contains("end=two", two);
        Assert.DoesNotContain("one", two);
    }

    [Fact]
    public async Task CancellationSuppressesResponseAndCancelsToken()
    {
        SlowState.Canceled = false;

        var result = await Cli.RunAsync(
            new[] { "mcp", "--stdio" },
            services: new SimpleServiceProvider(),
            input: string.Join(
                "\n",
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}""",
                """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"slow","arguments":{}}}""",
                """{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":2,"reason":"test"}}""") + "\n");

        Assert.Equal(0, result.ExitCode);

        var lines = result.NormalizedOut.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Single(lines);

        using var document = JsonDocument.Parse(lines[0]);
        Assert.Equal(1, document.RootElement.GetProperty("id").GetInt32());
        Assert.True(SlowState.Canceled);
    }

    [Fact]
    public async Task InstallPrintsClientConfigurationWithoutWritingFiles()
    {
        var result = await Cli.RunAsync(new[] { "mcp", "--install", "--client", "claude-code", "--print" });

        Assert.Equal(0, result.ExitCode);

        using var document = JsonDocument.Parse(result.Out);
        var server = document.RootElement
            .GetProperty("mcpServers")
            .GetProperty("RunesHela.Integration.Tests");

        Assert.False(string.IsNullOrEmpty(server.GetProperty("command").GetString()));
        Assert.Equal(
            new[] { "mcp", "--stdio" },
            server.GetProperty("args").EnumerateArray().Select(static value => value.GetString()).ToArray());

        var implicitInstall = await Cli.RunAsync(new[] { "mcp", "--print" });
        Assert.Equal(0, implicitInstall.ExitCode);
        Assert.Contains("\"mcpServers\"", implicitInstall.Out);
    }

    [Fact]
    public async Task InstallWritesAndMergesJsonConfiguration()
    {
        var directory = CreateTemporaryDirectory();
        var path = Path.Combine(directory, ".mcp.json");

        try
        {
            File.WriteAllText(
                path,
                """{"mcpServers":{"other":{"command":"other","args":[]}},"custom":true}""");

            var result = await Cli.RunAsync(new[] { "mcp", "--install", "--client", "cursor", "--path", path });

            Assert.Equal(0, result.ExitCode);
            Assert.Contains(path, result.NormalizedOut);

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;

            Assert.True(root.GetProperty("custom").GetBoolean());
            Assert.Equal("other", root.GetProperty("mcpServers").GetProperty("other").GetProperty("command").GetString());

            var server = root.GetProperty("mcpServers").GetProperty("RunesHela.Integration.Tests");
            Assert.Equal("mcp", server.GetProperty("args")[0].GetString());
            Assert.Equal("--stdio", server.GetProperty("args")[1].GetString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task InstallUsesServersKeyForVsCode()
    {
        var directory = CreateTemporaryDirectory();
        var path = Path.Combine(directory, "mcp.json");

        try
        {
            var result = await Cli.RunAsync(new[] { "mcp", "--install", "--client", "vscode", "--path", path });

            Assert.Equal(0, result.ExitCode);

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var server = document.RootElement
                .GetProperty("servers")
                .GetProperty("RunesHela.Integration.Tests");

            Assert.Equal("stdio", server.GetProperty("type").GetString());
            Assert.Equal("mcp", server.GetProperty("args")[0].GetString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task InstallWritesAndUpdatesCodexToml()
    {
        var directory = CreateTemporaryDirectory();
        var path = Path.Combine(directory, "config.toml");

        try
        {
            File.WriteAllText(path, "model = \"o3\"\n\n[mcp_servers.other]\ncommand = \"other\"\n");

            var first = await Cli.RunAsync(new[] { "mcp", "--install", "--client", "codex", "--path", path });
            Assert.Equal(0, first.ExitCode);

            var text = File.ReadAllText(path);
            Assert.Contains("model = \"o3\"", text);
            Assert.Contains("[mcp_servers.other]", text);
            Assert.Contains("command = \"other\"", text);
            Assert.Contains("[mcp_servers.\"RunesHela.Integration.Tests\"]", text);
            Assert.Contains("args = [\"mcp\", \"--stdio\"]", text);

            var second = await Cli.RunAsync(new[] { "mcp", "--install", "--client", "codex", "--path", path });
            Assert.Equal(0, second.ExitCode);

            var updated = File.ReadAllText(path);
            Assert.Equal(1, CountOccurrences(updated, "[mcp_servers.\"RunesHela.Integration.Tests\"]"));
            Assert.Contains("[mcp_servers.other]", updated);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task InstallRejectsUnknownClientAndMalformedExistingConfig()
    {
        var unknown = await Cli.RunAsync(new[] { "mcp", "--install", "--client", "nope" });

        Assert.Equal(2, unknown.ExitCode);
        Assert.Contains("Unknown MCP client 'nope'.", unknown.NormalizedError);
        Assert.Contains("Use 'claude-code', 'claude-desktop', 'cursor', 'vscode', or 'codex'.", unknown.NormalizedError);

        var directory = CreateTemporaryDirectory();
        var path = Path.Combine(directory, "bad.json");

        try
        {
            File.WriteAllText(path, "{not-json");

            var invalid = await Cli.RunAsync(new[] { "mcp", "--install", "--path", path });

            Assert.Equal(3, invalid.ExitCode);
            Assert.Contains("MCP configuration file", invalid.NormalizedError);
            Assert.Equal("{not-json", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task InstallHttpPrintsUrlConfigurationsPerClient()
    {
        var claudeCode = await Cli.RunAsync(new[] { "mcp", "--install", "--http", "--print" });

        Assert.Equal(0, claudeCode.ExitCode);

        using (var document = JsonDocument.Parse(claudeCode.Out))
        {
            var server = document.RootElement
                .GetProperty("mcpServers")
                .GetProperty("RunesHela.Integration.Tests");

            Assert.Equal("http", server.GetProperty("type").GetString());
            Assert.Equal("http://127.0.0.1:3000/mcp", server.GetProperty("url").GetString());
            Assert.False(server.TryGetProperty("command", out _));
        }

        var cursor = await Cli.RunAsync(new[] { "mcp", "--install", "--http", "--client", "cursor", "--print" });

        using (var document = JsonDocument.Parse(cursor.Out))
        {
            var server = document.RootElement
                .GetProperty("mcpServers")
                .GetProperty("RunesHela.Integration.Tests");

            Assert.Equal("http://127.0.0.1:3000/mcp", server.GetProperty("url").GetString());
            Assert.False(server.TryGetProperty("type", out _));
        }

        var vscode = await Cli.RunAsync(new[] { "mcp", "--install", "--http", "--client", "vscode", "--print" });

        using (var document = JsonDocument.Parse(vscode.Out))
        {
            var server = document.RootElement
                .GetProperty("servers")
                .GetProperty("RunesHela.Integration.Tests");

            Assert.Equal("http", server.GetProperty("type").GetString());
            Assert.Equal("http://127.0.0.1:3000/mcp", server.GetProperty("url").GetString());
        }

        var codex = await Cli.RunAsync(new[] { "mcp", "--install", "--http", "--client", "codex", "--print" });

        Assert.Equal(0, codex.ExitCode);
        Assert.Contains("[mcp_servers.\"RunesHela.Integration.Tests\"]", codex.Out);
        Assert.Contains("url = \"http://127.0.0.1:3000/mcp\"", codex.Out);
        Assert.DoesNotContain("command =", codex.Out);

        var custom = await Cli.RunAsync(new[]
        {
            "mcp", "--install", "--http", "--host", "0.0.0.0", "--port", "8080", "--print",
        });

        Assert.Equal(0, custom.ExitCode);
        Assert.Contains("http://127.0.0.1:8080/mcp", custom.Out);

        var explicitUrl = await Cli.RunAsync(new[]
        {
            "mcp", "--install", "--url", "https://mcp.example.com/mcp", "--print",
        });

        Assert.Equal(0, explicitUrl.ExitCode);
        Assert.Contains("https://mcp.example.com/mcp", explicitUrl.Out);
        Assert.Contains("\"type\": \"http\"", explicitUrl.Out);
    }

    [Fact]
    public async Task InstallHttpWritesAndMergesJsonAndToml()
    {
        var directory = CreateTemporaryDirectory();
        var jsonPath = Path.Combine(directory, ".mcp.json");
        var tomlPath = Path.Combine(directory, "config.toml");

        try
        {
            File.WriteAllText(jsonPath, """{"mcpServers":{"other":{"command":"other"}}}""");

            var jsonResult = await Cli.RunAsync(new[]
            {
                "mcp", "--install", "--http", "--client", "claude-code",
                "--url", "http://127.0.0.1:9000/mcp", "--path", jsonPath,
            });

            Assert.Equal(0, jsonResult.ExitCode);

            using (var document = JsonDocument.Parse(File.ReadAllText(jsonPath)))
            {
                var root = document.RootElement;
                Assert.Equal(
                    "other",
                    root.GetProperty("mcpServers").GetProperty("other").GetProperty("command").GetString());

                var server = root.GetProperty("mcpServers").GetProperty("RunesHela.Integration.Tests");
                Assert.Equal("http", server.GetProperty("type").GetString());
                Assert.Equal("http://127.0.0.1:9000/mcp", server.GetProperty("url").GetString());
            }

            File.WriteAllText(tomlPath, "model = \"o3\"\n");

            var tomlResult = await Cli.RunAsync(new[]
            {
                "mcp", "--install", "--http", "--client", "codex",
                "--host", "127.0.0.1", "--port", "9100", "--path", tomlPath,
            });

            Assert.Equal(0, tomlResult.ExitCode);

            var toml = File.ReadAllText(tomlPath);
            Assert.Contains("model = \"o3\"", toml);
            Assert.Contains("[mcp_servers.\"RunesHela.Integration.Tests\"]", toml);
            Assert.Contains("url = \"http://127.0.0.1:9100/mcp\"", toml);
            Assert.DoesNotContain("command =", toml);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task McpHelpAndUsageErrorsAreStructured()
    {
        var help = await Cli.RunAsync(new[] { "mcp", "--help" });

        Assert.Equal(0, help.ExitCode);
        Assert.Contains("--stdio", help.Out);
        Assert.Contains("--install", help.Out);
        Assert.Contains("--client <CLIENT>", help.Out);
        Assert.Contains("--print", help.Out);

        var conflict = await Cli.RunAsync(new[] { "mcp", "--stdio", "--install" });
        Assert.Equal(2, conflict.ExitCode);
        Assert.Contains("Option '--stdio' cannot be combined with '--install'.", conflict.NormalizedError);

        var missingClient = await Cli.RunAsync(new[] { "mcp", "--install", "--client" });
        Assert.Equal(2, missingClient.ExitCode);
        Assert.Contains("Option '--client' requires a value.", missingClient.NormalizedError);

        var missingPath = await Cli.RunAsync(new[] { "mcp", "--install", "--path=" });
        Assert.Equal(2, missingPath.ExitCode);
        Assert.Contains("Option '--path' requires a value.", missingPath.NormalizedError);
    }

    private static async Task<string[]> RunMcpAsync(params string[] messages)
    {
        var result = await Cli.RunAsync(
            new[] { "mcp", "--stdio" },
            input: string.Join("\n", messages) + "\n");

        Assert.Equal(0, result.ExitCode);
        return result.NormalizedOut.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    private static List<JsonElement> ParseMessages(string[] lines)
    {
        var messages = new List<JsonElement>();

        foreach (var line in lines)
        {
            using var document = JsonDocument.Parse(line);
            messages.Add(document.RootElement.Clone());
        }

        return messages;
    }

    private static Dictionary<string, JsonElement> ParseResponses(string[] lines)
    {
        var responses = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        foreach (var line in lines)
        {
            using var document = JsonDocument.Parse(line);
            var key = document.RootElement.TryGetProperty("id", out var id)
                && (id.ValueKind == JsonValueKind.Number || id.ValueKind == JsonValueKind.String)
                ? id.GetRawText()
                : "null";
            responses[key] = document.RootElement.Clone();
        }

        return responses;
    }

    private static string ReadResourceText(JsonElement response)
    {
        return response
            .GetProperty("result")
            .GetProperty("contents")[0]
            .GetProperty("text")
            .GetString()!;
    }

    private static string CreateTemporaryDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "runeshela-mcp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;

        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
