using System.Globalization;
using System.Text;

namespace RunesHela;

/// <summary>
/// Serves the generated command model as MCP tools over a JSON-RPC stdio transport.
/// </summary>
public static class RunesHelaMcpServer
{
    /// <summary>The latest Model Context Protocol version supported by this server.</summary>
    public const string LatestProtocolVersion = "2025-06-18";

    private static readonly string[] s_supportedVersions = { "2025-06-18", "2025-03-26", "2024-11-05" };
    private static readonly AsyncLocal<CaptureConsole?> s_capture = new();

    /// <summary>
    /// Runs the stdio server until the input stream ends.
    /// </summary>
    /// <param name="manifestJson">The generated MCP manifest.</param>
    /// <param name="appName">The application name reported during initialization.</param>
    /// <param name="version">The application version reported during initialization.</param>
    /// <param name="input">The JSON-RPC input stream, one message per line.</param>
    /// <param name="output">The JSON-RPC output stream.</param>
    /// <param name="invoke">Executes command-line arguments and returns the exit code.</param>
    /// <returns><c>0</c> when the stream ended normally.</returns>
    public static int Run(
        string manifestJson,
        string appName,
        string version,
        TextReader input,
        TextWriter output,
        Func<string[], int> invoke)
    {
        ArgumentNullException.ThrowIfNull(invoke);

        return Run(
            manifestJson,
            appName,
            version,
            input,
            output,
            (args, _) => new ValueTask<int>(invoke(args)));
    }

    /// <summary>
    /// Runs the stdio server until the input stream ends, with cancellation and MCP resources.
    /// Requests are processed concurrently; each tool call can be cancelled with
    /// <c>notifications/cancelled</c>.
    /// </summary>
    /// <param name="manifestJson">The generated MCP manifest.</param>
    /// <param name="appName">The application name reported during initialization.</param>
    /// <param name="version">The application version reported during initialization.</param>
    /// <param name="input">The JSON-RPC input stream, one message per line.</param>
    /// <param name="output">The JSON-RPC output stream.</param>
    /// <param name="invoke">Executes command-line arguments with a cancellation token and returns the exit code.</param>
    /// <param name="describeJson">The generated <c>describe</c> document exposed as a resource, or <see langword="null"/>.</param>
    /// <param name="docsMarkdown">The generated Markdown documentation exposed as a resource, or <see langword="null"/>.</param>
    /// <param name="configSchema">The generated configuration JSON Schema exposed as a resource, or <see langword="null"/>.</param>
    /// <param name="helpText">The root help text exposed as a resource, or <see langword="null"/>.</param>
    /// <returns><c>0</c> when the stream ended normally.</returns>
    public static int Run(
        string manifestJson,
        string appName,
        string version,
        TextReader input,
        TextWriter output,
        Func<string[], CancellationToken, ValueTask<int>> invoke,
        string? describeJson = null,
        string? docsMarkdown = null,
        string? configSchema = null,
        string? helpText = null)
    {
        ArgumentNullException.ThrowIfNull(manifestJson);
        ArgumentNullException.ThrowIfNull(appName);
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(invoke);

        var resources = BuildResources(describeJson, docsMarkdown, configSchema, helpText);
        return RunCoreAsync(manifestJson, appName, version, input, output, invoke, resources)
            .GetAwaiter()
            .GetResult();
    }

    /// <summary>
    /// Runs the MCP Streamable HTTP transport until the token is cancelled or Ctrl+C is pressed.
    /// The server exposes a single endpoint at <c>/mcp</c> (and <c>/</c>) accepting JSON-RPC
    /// over HTTP POST, optional <c>Mcp-Session-Id</c> sessions, and cancellation notifications.
    /// </summary>
    /// <param name="manifestJson">The generated MCP manifest.</param>
    /// <param name="appName">The application name reported during initialization.</param>
    /// <param name="version">The application version reported during initialization.</param>
    /// <param name="host">The bind address, such as <c>127.0.0.1</c> or <c>localhost</c>.</param>
    /// <param name="port">The TCP port; <c>0</c> selects an ephemeral port.</param>
    /// <param name="invoke">Executes command-line arguments with a cancellation token and returns the exit code.</param>
    /// <param name="describeJson">The generated <c>describe</c> document exposed as a resource, or <see langword="null"/>.</param>
    /// <param name="docsMarkdown">The generated Markdown documentation exposed as a resource, or <see langword="null"/>.</param>
    /// <param name="configSchema">The generated configuration JSON Schema exposed as a resource, or <see langword="null"/>.</param>
    /// <param name="helpText">The root help text exposed as a resource, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">A token used to stop the server.</param>
    /// <returns><c>0</c> after a clean shutdown.</returns>
    public static int RunHttp(
        string manifestJson,
        string appName,
        string version,
        string host,
        int port,
        Func<string[], CancellationToken, ValueTask<int>> invoke,
        string? describeJson = null,
        string? docsMarkdown = null,
        string? configSchema = null,
        string? helpText = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(manifestJson);
        ArgumentNullException.ThrowIfNull(appName);
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(invoke);

        if (port < 0 || port > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }

        var resources = BuildResources(describeJson, docsMarkdown, configSchema, helpText);
        return RunesHelaMcpHttpServer.Run(
            manifestJson,
            appName,
            version,
            host,
            port,
            invoke,
            resources,
            cancellationToken);
    }

    private static async Task<int> RunCoreAsync(
        string manifestJson,
        string appName,
        string version,
        TextReader input,
        TextWriter output,
        Func<string[], CancellationToken, ValueTask<int>> invoke,
        List<Resource> resources)
    {
        var manifest = JsonParser.Parse(manifestJson);
        var tools = new Dictionary<string, JsonValue>(StringComparer.Ordinal);
        var toolsElement = JsonValue.Array(new List<JsonValue>());

        if (manifest.TryGetProperty("tools", out var manifestTools) && manifestTools.Kind == JsonKind.Array)
        {
            toolsElement = manifestTools;

            foreach (var tool in manifestTools.Items!)
            {
                if (tool.TryGetProperty("name", out var name) && name.Kind == JsonKind.String)
                {
                    tools[name.Text] = tool;
                }
            }
        }

        var context = new ServerContext(appName, version, output, tools, toolsElement, resources, invoke);

        var prompts = new List<JsonValue>();
        var promptIndex = new Dictionary<string, JsonValue>(StringComparer.Ordinal);
        ParseManifestPrompts(manifest, prompts, promptIndex);
        context.Prompts = prompts;
        context.PromptIndex = promptIndex;

        Action<string> listChangedHandler = method => context.Write(BuildListChangedNotification(method));
        Action<string> resourceUpdatedHandler = uri =>
        {
            lock (context.SubscriptionsLock)
            {
                if (!context.ResourceSubscriptions.Contains(uri))
                {
                    return;
                }
            }

            context.Write(BuildResourceUpdatedNotification(uri));
        };
        RunesHelaMcpNotifications.ListChanged += listChangedHandler;
        RunesHelaMcpNotifications.ResourceUpdated += resourceUpdatedHandler;

        var pendingLock = new object();
        var pending = new Dictionary<string, CancellationTokenSource>(StringComparer.Ordinal);
        var tasks = new List<Task>();

        using var consoleScope = ConsoleCaptureScope.Install();

        try
        {
            while (true)
            {
                var line = input.ReadLine();

                if (line is null)
                {
                    break;
                }

                if (line.Length == 0)
                {
                    continue;
                }

                Dispatch(line, context, pending, pendingLock, tasks);
            }

            if (tasks.Count > 0)
            {
                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
        }
        finally
        {
            RunesHelaMcpNotifications.ListChanged -= listChangedHandler;
            RunesHelaMcpNotifications.ResourceUpdated -= resourceUpdatedHandler;
        }

        return RunesHelaExitCode.Success;
    }

    private static void Dispatch(
        string line,
        ServerContext context,
        Dictionary<string, CancellationTokenSource> pending,
        object pendingLock,
        List<Task> tasks)
    {
        JsonValue root;

        try
        {
            root = JsonParser.Parse(line);
        }
        catch (JsonParseException)
        {
            context.Write(Error(null, -32700, "Parse error"));
            return;
        }

        if (root.Kind != JsonKind.Object)
        {
            context.Write(Error(null, -32600, "Invalid Request"));
            return;
        }

        JsonValue? id = null;

        if (root.TryGetProperty("id", out var idElement) && idElement.Kind != JsonKind.Null)
        {
            id = idElement;
        }

        if (!root.TryGetProperty("method", out var methodElement) || methodElement.Kind != JsonKind.String)
        {
            if (id is not null)
            {
                context.Write(Error(id, -32600, "Invalid Request"));
            }

            return;
        }

        var method = methodElement.Text;

        switch (method)
        {
            case "initialize":
                if (id is not null)
                {
                    context.Write(Result(
                        id,
                        BuildInitializeResult(
                            context.AppName,
                            context.Version,
                            context.Resources,
                            context.Prompts.Count > 0,
                            root)));
                }

                return;

            case "notifications/initialized":
                return;

            case "notifications/cancelled":
                CancelRequest(root, pending, pendingLock);
                return;

            case "ping":
                if (id is not null)
                {
                    context.Write(Result(id, "{}"));
                }

                return;

            case "tools/list":
                if (id is not null)
                {
                    context.Write(Result(id, "{\"tools\":" + JsonWriter.ToJson(context.ToolsElement) + "}"));
                }

                return;

            case "logging/setLevel":
            {
                if (id is null)
                {
                    return;
                }

                if (!TryGetLogLevel(root, out var level, out var levelError))
                {
                    context.Write(Error(id, -32602, levelError!));
                    return;
                }

                context.LogLevel = level;
                context.Write(Result(id, "{}"));
                return;
            }

            case "tools/call":
            {
                if (!TryGetToolCall(root, context.Tools, out var toolName, out var args, out var error))
                {
                    if (id is not null)
                    {
                        context.Write(Error(id, -32602, error!));
                    }

                    return;
                }

                var cts = new CancellationTokenSource();
                var key = id is null ? string.Empty : Id(id);

                if (id is not null)
                {
                    lock (pendingLock)
                    {
                        pending[key] = cts;
                    }
                }

                var progressToken = TryGetProgressToken(root, out var token) ? token : null;
                tasks.Add(Task.Run(
                    () => RunToolCallAsync(context, id, toolName, args, progressToken, cts, key, pending, pendingLock)));
                return;
            }

            case "resources/list":
                if (id is not null)
                {
                    context.Write(Result(id, BuildResourceList(context.Resources)));
                }

                return;

            case "resources/read":
                if (id is not null)
                {
                    context.Write(BuildResourceReadResponse(id, root, context.Resources));
                }

                return;

            case "prompts/list":
                if (id is not null)
                {
                    context.Write(Result(id, BuildPromptsListResult(context.Prompts)));
                }

                return;

            case "prompts/get":
                if (id is not null)
                {
                    context.Write(BuildPromptGetResponse(id, root, context.PromptIndex));
                }

                return;

            case "resources/subscribe":
            case "resources/unsubscribe":
            {
                if (id is null)
                {
                    return;
                }

                if (!TryGetSubscribedResourceUri(root, context.Resources, out var uri, out var code, out var message))
                {
                    context.Write(Error(id, code, message));
                    return;
                }

                lock (context.SubscriptionsLock)
                {
                    if (method == "resources/subscribe")
                    {
                        context.ResourceSubscriptions.Add(uri);
                    }
                    else
                    {
                        context.ResourceSubscriptions.Remove(uri);
                    }
                }

                context.Write(Result(id, "{}"));
                return;
            }

            default:
                if (id is not null)
                {
                    context.Write(Error(id, -32601, "Method not found: " + method));
                }

                return;
        }
    }

    internal static bool TryGetToolCall(
        JsonValue root,
        Dictionary<string, JsonValue> tools,
        out string toolName,
        out string[] args,
        out string? error)
    {
        toolName = string.Empty;
        args = Array.Empty<string>();
        error = null;

        if (!root.TryGetProperty("params", out var parameters) || parameters.Kind != JsonKind.Object)
        {
            error = "Missing tool parameters.";
            return false;
        }

        if (!parameters.TryGetProperty("name", out var nameElement) || nameElement.Kind != JsonKind.String)
        {
            error = "Missing tool name.";
            return false;
        }

        var name = nameElement.Text;

        if (!tools.TryGetValue(name, out var tool))
        {
            error = "Unknown tool '" + name + "'.";
            return false;
        }

        toolName = name;
        var arguments = JsonValue.Object(new Dictionary<string, JsonValue>(StringComparer.Ordinal));

        if (parameters.TryGetProperty("arguments", out var argumentsElement) && argumentsElement.Kind == JsonKind.Object)
        {
            arguments = argumentsElement;
        }

        return TryBuildArguments(tool, arguments, out args, out error);
    }

    private static async Task RunToolCallAsync(
        ServerContext context,
        JsonValue? id,
        string toolName,
        string[] args,
        JsonValue? progressToken,
        CancellationTokenSource cts,
        string key,
        Dictionary<string, CancellationTokenSource> pending,
        object pendingLock)
    {
        try
        {
            var token = cts.Token;

            if (progressToken is not null)
            {
                context.Write(BuildProgressNotification(progressToken, 0, 1, "started " + toolName));
            }

            if (ShouldSendLog(context.LogLevel, "info"))
            {
                context.Write(BuildLogNotification("info", "runeshela", "tools/call " + toolName + " started"));
            }

            var ambient = new McpNotificationContext
            {
                GetLogLevel = () => context.LogLevel,
                ProgressToken = progressToken,
                Send = context.Write,
            };
            var previousAmbient = RunesHelaMcpAmbient.Current.Value;
            RunesHelaMcpAmbient.Current.Value = ambient;

            int exitCode;
            string stdout;
            string stderr;

            try
            {
                (exitCode, stdout, stderr) = await ExecuteAsync(context.Invoke, args, token).ConfigureAwait(false);
            }
            finally
            {
                RunesHelaMcpAmbient.Current.Value = previousAmbient;
            }

            if (token.IsCancellationRequested)
            {
                return;
            }

            if (progressToken is not null && !ambient.ReportedProgress)
            {
                context.Write(BuildProgressNotification(
                    progressToken,
                    1,
                    1,
                    "completed " + toolName + " with exit code " + exitCode.ToString(CultureInfo.InvariantCulture)));
            }

            var completionLevel = exitCode == 0 ? "info" : "error";

            if (ShouldSendLog(context.LogLevel, completionLevel))
            {
                context.Write(BuildLogNotification(
                    completionLevel,
                    "runeshela",
                    "tools/call " + toolName + " completed with exit code "
                        + exitCode.ToString(CultureInfo.InvariantCulture)));
            }

            if (id is not null)
            {
                context.Write(Result(id, BuildToolResult(stdout, stderr, exitCode)));
            }
        }
        finally
        {
            if (id is not null)
            {
                lock (pendingLock)
                {
                    pending.Remove(key);
                }
            }

            cts.Dispose();
        }
    }

    private static void CancelRequest(
        JsonValue root,
        Dictionary<string, CancellationTokenSource> pending,
        object pendingLock)
    {
        if (!root.TryGetProperty("params", out var parameters) ||
            parameters.Kind != JsonKind.Object ||
            !parameters.TryGetProperty("requestId", out var requestId) ||
            requestId.Kind == JsonKind.Null)
        {
            return;
        }

        var key = JsonWriter.ToJson(requestId);
        CancellationTokenSource? cts;

        lock (pendingLock)
        {
            pending.TryGetValue(key, out cts);
        }

        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    internal static string BuildInitializeResult(
        string appName,
        string version,
        List<Resource> resources,
        bool hasPrompts,
        JsonValue root)
    {
        var protocol = LatestProtocolVersion;

        if (root.TryGetProperty("params", out var parameters) &&
            parameters.Kind == JsonKind.Object &&
            parameters.TryGetProperty("protocolVersion", out var requested) &&
            requested.Kind == JsonKind.String &&
            IsSupportedProtocolVersion(requested.Text))
        {
            protocol = requested.Text;
        }

        var builder = new StringBuilder();
        builder.Append("{\"protocolVersion\":").Append(Quote(protocol));
        builder.Append(",\"capabilities\":{\"tools\":{\"listChanged\":true}");

        if (resources.Count > 0)
        {
            builder.Append(",\"resources\":{\"listChanged\":true,\"subscribe\":true}");
        }

        if (hasPrompts)
        {
            builder.Append(",\"prompts\":{\"listChanged\":true}");
        }

        builder.Append(",\"logging\":{}");
        builder.Append("},\"serverInfo\":{\"name\":").Append(Quote(appName));
        builder.Append(",\"version\":").Append(Quote(version)).Append("}}");
        return builder.ToString();
    }

    internal static string BuildListChangedNotification(string method)
    {
        return "{\"jsonrpc\":\"2.0\",\"method\":" + Quote(method) + "}";
    }

    internal static string BuildResourceUpdatedNotification(string uri)
    {
        return "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/resources/updated\",\"params\":{\"uri\":"
            + Quote(uri) + "}}";
    }

    internal static bool TryGetSubscribedResourceUri(
        JsonValue root,
        List<Resource> resources,
        out string uri,
        out int errorCode,
        out string errorMessage)
    {
        uri = string.Empty;
        errorCode = 0;
        errorMessage = string.Empty;

        if (!root.TryGetProperty("params", out var parameters) ||
            parameters.Kind != JsonKind.Object ||
            !parameters.TryGetProperty("uri", out var uriElement) ||
            uriElement.Kind != JsonKind.String)
        {
            errorCode = -32602;
            errorMessage = "Missing resource URI.";
            return false;
        }

        var candidate = uriElement.Text;

        foreach (var resource in resources)
        {
            if (string.Equals(resource.Uri, candidate, StringComparison.Ordinal))
            {
                uri = candidate;
                return true;
            }
        }

        errorCode = -32002;
        errorMessage = "Resource not found: " + candidate;
        return false;
    }

    internal static string BuildLogNotification(string level, string logger, string message)
    {
        return "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/message\",\"params\":{\"level\":"
            + Quote(level) + ",\"logger\":" + Quote(logger) + ",\"data\":" + Quote(message) + "}}";
    }

    internal static string BuildProgressNotification(
        JsonValue progressToken,
        int progress,
        int total,
        string? message = null)
    {
        var builder = new StringBuilder();
        builder.Append("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/progress\",\"params\":{\"progressToken\":")
            .Append(JsonWriter.ToJson(progressToken))
            .Append(",\"progress\":").Append(progress.ToString(CultureInfo.InvariantCulture))
            .Append(",\"total\":").Append(total.ToString(CultureInfo.InvariantCulture));

        if (!string.IsNullOrEmpty(message))
        {
            builder.Append(",\"message\":").Append(Quote(message!));
        }

        builder.Append("}}");
        return builder.ToString();
    }

    internal static bool TryGetProgressToken(JsonValue root, out JsonValue token)
    {
        token = JsonValue.Null;

        if (!root.TryGetProperty("params", out var parameters) ||
            parameters.Kind != JsonKind.Object ||
            !parameters.TryGetProperty("_meta", out var meta) ||
            meta.Kind != JsonKind.Object ||
            !meta.TryGetProperty("progressToken", out var value))
        {
            return false;
        }

        if (value.Kind != JsonKind.String && value.Kind != JsonKind.Number)
        {
            return false;
        }

        token = value;
        return true;
    }

    internal static bool TryGetLogLevel(JsonValue root, out string level, out string? error)
    {
        level = string.Empty;
        error = null;

        if (!root.TryGetProperty("params", out var parameters) ||
            parameters.Kind != JsonKind.Object ||
            !parameters.TryGetProperty("level", out var levelElement) ||
            levelElement.Kind != JsonKind.String)
        {
            error = "Missing log level.";
            return false;
        }

        var normalized = levelElement.Text.ToLowerInvariant();

        if (!IsValidLogLevel(normalized))
        {
            error = "Unknown log level '" + levelElement.Text + "'.";
            return false;
        }

        level = normalized;
        return true;
    }

    internal static bool IsValidLogLevel(string level)
    {
        return Severity(level) >= 0;
    }

    internal static bool ShouldSendLog(string? configuredLevel, string level)
    {
        if (configuredLevel is null)
        {
            return false;
        }

        var configured = Severity(configuredLevel);
        var message = Severity(level);
        return configured >= 0 && message >= 0 && message <= configured;
    }

    private static int Severity(string level)
    {
        switch (level)
        {
            case "emergency":
                return 0;
            case "alert":
                return 1;
            case "critical":
                return 2;
            case "error":
                return 3;
            case "warning":
                return 4;
            case "notice":
                return 5;
            case "info":
                return 6;
            case "debug":
                return 7;
            default:
                return -1;
        }
    }

    internal static void ParseManifestPrompts(
        JsonValue manifest,
        List<JsonValue> prompts,
        Dictionary<string, JsonValue> promptIndex)
    {
        if (!manifest.TryGetProperty("prompts", out var manifestPrompts) || manifestPrompts.Kind != JsonKind.Array)
        {
            return;
        }

        foreach (var prompt in manifestPrompts.Items!)
        {
            if (prompt.Kind != JsonKind.Object ||
                !prompt.TryGetProperty("name", out var name) ||
                name.Kind != JsonKind.String)
            {
                continue;
            }

            prompts.Add(prompt);
            promptIndex[name.Text] = prompt;
        }
    }

    internal static string BuildPromptsListResult(List<JsonValue> prompts)
    {
        var builder = new StringBuilder("{\"prompts\":[");

        for (var i = 0; i < prompts.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(',');
            }

            var prompt = prompts[i];
            builder.Append('{');

            if (prompt.TryGetProperty("name", out var name) && name.Kind == JsonKind.String)
            {
                builder.Append("\"name\":").Append(Quote(name.Text));
            }

            if (prompt.TryGetProperty("title", out var title) && title.Kind == JsonKind.String)
            {
                builder.Append(",\"title\":").Append(Quote(title.Text));
            }

            if (prompt.TryGetProperty("description", out var description) && description.Kind == JsonKind.String)
            {
                builder.Append(",\"description\":").Append(Quote(description.Text));
            }

            if (prompt.TryGetProperty("arguments", out var arguments) && arguments.Kind == JsonKind.Array)
            {
                builder.Append(",\"arguments\":").Append(JsonWriter.ToJson(arguments));
            }

            builder.Append('}');
        }

        builder.Append("]}");
        return builder.ToString();
    }

    internal static string BuildPromptGetResponse(
        JsonValue id,
        JsonValue root,
        Dictionary<string, JsonValue> promptIndex)
    {
        if (!root.TryGetProperty("params", out var parameters) ||
            parameters.Kind != JsonKind.Object ||
            !parameters.TryGetProperty("name", out var nameElement) ||
            nameElement.Kind != JsonKind.String)
        {
            return Error(id, -32602, "Missing prompt name.");
        }

        var name = nameElement.Text;

        if (!promptIndex.TryGetValue(name, out var prompt))
        {
            return Error(id, -32602, "Unknown prompt '" + name + "'.");
        }

        var message = string.Empty;

        if (prompt.TryGetProperty("x-runeshela-message", out var messageElement) &&
            messageElement.Kind == JsonKind.String)
        {
            message = messageElement.Text;
        }

        var description = string.Empty;

        if (prompt.TryGetProperty("description", out var descriptionElement) &&
            descriptionElement.Kind == JsonKind.String)
        {
            description = descriptionElement.Text;
        }

        if (parameters.TryGetProperty("arguments", out var arguments) && arguments.Kind == JsonKind.Object)
        {
            foreach (var argument in arguments.Properties!)
            {
                if (argument.Value.Kind != JsonKind.String)
                {
                    return Error(id, -32602, "Prompt argument '" + argument.Key + "' must be a string.");
                }

                if (string.Equals(argument.Key, "request", StringComparison.Ordinal) &&
                    argument.Value.Text.Length > 0)
                {
                    message += "\n\nUser request: " + argument.Value.Text;
                }
            }
        }

        var result = "{\"description\":" + Quote(description)
            + ",\"messages\":[{\"role\":\"user\",\"content\":{\"type\":\"text\",\"text\":"
            + Quote(message) + "}}]}";
        return Result(id, result);
    }

    internal static bool IsSupportedProtocolVersion(string version)
    {
        foreach (var supported in s_supportedVersions)
        {
            if (string.Equals(supported, version, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    internal static List<Resource> BuildResources(
        string? describeJson,
        string? docsMarkdown,
        string? configSchema,
        string? helpText)
    {
        var resources = new List<Resource>();

        if (!string.IsNullOrEmpty(describeJson))
        {
            resources.Add(new Resource(
                "runeshela://describe",
                "describe",
                "Command model",
                "Full command model JSON, including every command, option, argument, default, ENV, and config key.",
                "application/json",
                describeJson!));
        }

        if (!string.IsNullOrEmpty(docsMarkdown))
        {
            resources.Add(new Resource(
                "runeshela://docs",
                "docs",
                "Documentation",
                "Generated Markdown documentation for every command.",
                "text/markdown",
                docsMarkdown!));
        }

        if (!string.IsNullOrEmpty(configSchema))
        {
            resources.Add(new Resource(
                "runeshela://schema",
                "schema",
                "Configuration schema",
                "JSON Schema 2020-12 for configuration files.",
                "application/schema+json",
                configSchema!));
        }

        if (!string.IsNullOrEmpty(helpText))
        {
            resources.Add(new Resource(
                "runeshela://help",
                "help",
                "Help",
                "Human-readable help for the application root.",
                "text/plain",
                helpText!));
        }

        return resources;
    }

    internal static string BuildResourceList(List<Resource> resources)
    {
        var builder = new StringBuilder("{\"resources\":[");

        for (var i = 0; i < resources.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(',');
            }

            var resource = resources[i];
            builder.Append("{\"uri\":").Append(Quote(resource.Uri));
            builder.Append(",\"name\":").Append(Quote(resource.Name));
            builder.Append(",\"title\":").Append(Quote(resource.Title));
            builder.Append(",\"description\":").Append(Quote(resource.Description));
            builder.Append(",\"mimeType\":").Append(Quote(resource.MimeType));
            builder.Append('}');
        }

        builder.Append("]}");
        return builder.ToString();
    }

    internal static string BuildResourceReadResponse(JsonValue id, JsonValue root, List<Resource> resources)
    {
        if (!root.TryGetProperty("params", out var parameters) ||
            parameters.Kind != JsonKind.Object ||
            !parameters.TryGetProperty("uri", out var uriElement) ||
            uriElement.Kind != JsonKind.String)
        {
            return Error(id, -32602, "Missing resource URI.");
        }

        var uri = uriElement.Text;

        foreach (var resource in resources)
        {
            if (string.Equals(resource.Uri, uri, StringComparison.Ordinal))
            {
                var result = "{\"contents\":[{\"uri\":" + Quote(resource.Uri)
                    + ",\"mimeType\":" + Quote(resource.MimeType)
                    + ",\"text\":" + Quote(resource.Text) + "}]}";
                return Result(id, result);
            }
        }

        return Error(id, -32002, "Resource not found: " + uri);
    }

    private static bool TryBuildArguments(
        JsonValue tool,
        JsonValue arguments,
        out string[] args,
        out string? error)
    {
        error = null;
        var command = new List<string>();

        if (tool.TryGetProperty("x-runeshela-path", out var pathElement) && pathElement.Kind == JsonKind.String)
        {
            foreach (var part in pathElement.Text.Split(' '))
            {
                command.Add(part);
            }
        }

        if (!tool.TryGetProperty("inputSchema", out var schema) ||
            schema.Kind != JsonKind.Object ||
            !schema.TryGetProperty("properties", out var properties) ||
            properties.Kind != JsonKind.Object)
        {
            args = command.ToArray();
            return true;
        }

        var positionals = new List<Positional>();
        var options = new List<string>();

        foreach (var argument in arguments.Properties!)
        {
            if (!properties.TryGetProperty(argument.Key, out var propertySchema))
            {
                error = "Unknown argument '" + argument.Key + "'.";
                args = Array.Empty<string>();
                return false;
            }

            if (propertySchema.TryGetProperty("x-runeshela-position", out var positionElement) &&
                positionElement.TryGetInt32(out var position))
            {
                if (!TryAddPositionals(argument.Key, argument.Value, position, positionals, out error))
                {
                    args = Array.Empty<string>();
                    return false;
                }

                continue;
            }

            if (propertySchema.TryGetProperty("x-runeshela-option", out var optionElement) &&
                optionElement.Kind == JsonKind.String)
            {
                if (!TryAddOption(argument.Key, optionElement.Text, argument.Value, propertySchema, options, out error))
                {
                    args = Array.Empty<string>();
                    return false;
                }

                continue;
            }

            if (propertySchema.TryGetProperty("x-runeshela-global", out var globalElement) &&
                globalElement.Kind == JsonKind.String &&
                globalElement.Text == "yes")
            {
                if (argument.Value.Kind == JsonKind.Boolean && argument.Value.Text == "true")
                {
                    options.Add("--yes");
                }
            }
        }

        positionals.Sort(static (left, right) => left.Position.CompareTo(right.Position));

        foreach (var positional in positionals)
        {
            command.Add(positional.Value);
        }

        command.AddRange(options);
        args = command.ToArray();
        return true;
    }

    private static bool TryAddPositionals(
        string name,
        JsonValue value,
        int position,
        List<Positional> positionals,
        out string? error)
    {
        error = null;

        if (value.Kind == JsonKind.Array)
        {
            foreach (var item in value.Items!)
            {
                if (!TryGetScalar(item, out var text))
                {
                    error = "Argument '" + name + "' must contain scalar values.";
                    return false;
                }

                positionals.Add(new Positional(position, text));
            }

            return true;
        }

        if (value.Kind == JsonKind.Null)
        {
            return true;
        }

        if (!TryGetScalar(value, out var scalar))
        {
            error = "Argument '" + name + "' must be a scalar value.";
            return false;
        }

        positionals.Add(new Positional(position, scalar));
        return true;
    }

    private static bool TryAddOption(
        string name,
        string optionName,
        JsonValue value,
        JsonValue propertySchema,
        List<string> options,
        out string? error)
    {
        error = null;

        if (value.Kind == JsonKind.Null)
        {
            return true;
        }

        if (propertySchema.TryGetProperty("type", out var typeElement) &&
            typeElement.Kind == JsonKind.String &&
            typeElement.Text == "boolean" &&
            value.Kind == JsonKind.Boolean)
        {
            if (value.Text == "true")
            {
                options.Add("--" + optionName);
            }
            else if (propertySchema.TryGetProperty("x-runeshela-negatable", out var negatable) &&
                     negatable.Kind == JsonKind.Boolean &&
                     negatable.Text == "true")
            {
                options.Add("--no-" + optionName);
            }

            return true;
        }

        if (value.Kind == JsonKind.Array)
        {
            foreach (var item in value.Items!)
            {
                if (!TryGetScalar(item, out var text))
                {
                    error = "Option '" + name + "' must contain scalar values.";
                    return false;
                }

                options.Add("--" + optionName);
                options.Add(text);
            }

            return true;
        }

        if (!TryGetScalar(value, out var scalar))
        {
            error = "Option '" + name + "' must be a scalar value.";
            return false;
        }

        options.Add("--" + optionName);
        options.Add(scalar);
        return true;
    }

    private static bool TryGetScalar(JsonValue value, out string text)
    {
        switch (value.Kind)
        {
            case JsonKind.String:
            case JsonKind.Number:
            case JsonKind.Boolean:
                text = value.Text;
                return true;

            default:
                text = string.Empty;
                return false;
        }
    }

    internal static async ValueTask<(int ExitCode, string Stdout, string Stderr)> ExecuteAsync(
        Func<string[], CancellationToken, ValueTask<int>> invoke,
        string[] args,
        CancellationToken cancellationToken)
    {
        var previousConsole = RunesHelaConsole.Current;
        var previousInteractive = RunesHelaConsole.Interactive;
        var previousCapture = s_capture.Value;
        var capture = new CaptureConsole();

        s_capture.Value = capture;
        RunesHelaConsole.Current = capture;
        RunesHelaConsole.Interactive = capture;

        try
        {
            var exitCode = await invoke(args, cancellationToken).ConfigureAwait(false);
            return (exitCode, capture.OutWriter.ToString(), capture.ErrorWriter.ToString());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return (RunesHelaExitCode.Interrupted, capture.OutWriter.ToString(), capture.ErrorWriter.ToString());
        }
        catch (Exception exception)
        {
            var stderr = capture.ErrorWriter.ToString();
            stderr += "RunesHela: " + exception.Message;
            return (RunesHelaExitCode.Failure, capture.OutWriter.ToString(), stderr);
        }
        finally
        {
            RunesHelaConsole.Current = previousConsole;
            RunesHelaConsole.Interactive = previousInteractive;
            s_capture.Value = previousCapture;
        }
    }

    internal static string BuildToolResult(string stdout, string stderr, int exitCode)
    {
        var builder = new StringBuilder();
        builder.Append("{\"content\":[");

        var first = true;

        if (stdout.Length > 0)
        {
            AppendTextItem(builder, stdout, ref first);
        }

        if (stderr.Length > 0)
        {
            AppendTextItem(builder, stderr, ref first);
        }

        if (first)
        {
            AppendTextItem(builder, string.Empty, ref first);
        }

        builder.Append("],\"isError\":").Append(exitCode == 0 ? "false" : "true");
        builder.Append(",\"structuredContent\":{\"exitCode\":").Append(exitCode).Append("}}");
        return builder.ToString();
    }

    private static void AppendTextItem(StringBuilder builder, string text, ref bool first)
    {
        if (!first)
        {
            builder.Append(',');
        }

        builder.Append("{\"type\":\"text\",\"text\":");
        JsonWriter.WriteString(builder, text);
        builder.Append('}');
        first = false;
    }

    internal static string Result(JsonValue? id, string result)
    {
        return "{\"jsonrpc\":\"2.0\",\"id\":" + Id(id) + ",\"result\":" + result + "}";
    }

    internal static string Error(JsonValue? id, int code, string message)
    {
        return "{\"jsonrpc\":\"2.0\",\"id\":" + Id(id)
            + ",\"error\":{\"code\":" + code + ",\"message\":" + Quote(message) + "}}";
    }

    internal static string Id(JsonValue? id)
    {
        return id is null ? "null" : JsonWriter.ToJson(id);
    }

    internal static string Quote(string value)
    {
        var builder = new StringBuilder(value.Length + 2);
        JsonWriter.WriteString(builder, value);
        return builder.ToString();
    }

    private readonly struct Positional
    {
        public Positional(int position, string value)
        {
            Position = position;
            Value = value;
        }

        public int Position { get; }

        public string Value { get; }
    }

    private sealed class ServerContext
    {
        private readonly object _writeLock = new();

        public ServerContext(
            string appName,
            string version,
            TextWriter output,
            Dictionary<string, JsonValue> tools,
            JsonValue toolsElement,
            List<Resource> resources,
            Func<string[], CancellationToken, ValueTask<int>> invoke)
        {
            AppName = appName;
            Version = version;
            Output = output;
            Tools = tools;
            ToolsElement = toolsElement;
            Resources = resources;
            Invoke = invoke;
        }

        public string AppName { get; }

        public string Version { get; }

        public TextWriter Output { get; }

        public Dictionary<string, JsonValue> Tools { get; }

        public JsonValue ToolsElement { get; }

        public List<Resource> Resources { get; }

        public Func<string[], CancellationToken, ValueTask<int>> Invoke { get; }

        public List<JsonValue> Prompts { get; set; } = new();

        public Dictionary<string, JsonValue> PromptIndex { get; set; } = new(StringComparer.Ordinal);

        public string? LogLevel { get; set; }

        public HashSet<string> ResourceSubscriptions { get; } = new(StringComparer.Ordinal);

        public object SubscriptionsLock { get; } = new();

        public void Write(string message)
        {
            lock (_writeLock)
            {
                Output.WriteLine(message);
                Output.Flush();
            }
        }
    }

    internal sealed class Resource
    {
        public Resource(string uri, string name, string title, string description, string mimeType, string text)
        {
            Uri = uri;
            Name = name;
            Title = title;
            Description = description;
            MimeType = mimeType;
            Text = text;
        }

        public string Uri { get; }

        public string Name { get; }

        public string Title { get; }

        public string Description { get; }

        public string MimeType { get; }

        public string Text { get; }
    }

    internal sealed class ConsoleCaptureScope : IDisposable
    {
        private readonly TextWriter _previousOut;
        private readonly TextWriter _previousError;

        private ConsoleCaptureScope()
        {
            _previousOut = Console.Out;
            _previousError = Console.Error;
            Console.SetOut(new RoutingTextWriter(useError: false));
            Console.SetError(new RoutingTextWriter(useError: true));
        }

        public static ConsoleCaptureScope Install()
        {
            return new ConsoleCaptureScope();
        }

        public void Dispose()
        {
            Console.SetOut(_previousOut);
            Console.SetError(_previousError);
        }
    }

    private sealed class RoutingTextWriter : TextWriter
    {
        private readonly bool _useError;

        public RoutingTextWriter(bool useError)
        {
            _useError = useError;
        }

        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value)
        {
            var target = Target();
            target?.Write(value);
        }

        public override void Write(string? value)
        {
            if (value is not null)
            {
                Target()?.Write(value);
            }
        }

        public override void Write(char[] buffer, int index, int count)
        {
            Target()?.Write(buffer, index, count);
        }

        public override void Write(ReadOnlySpan<char> buffer)
        {
            var target = Target();

            if (target is not null)
            {
                target.Write(buffer);
            }
        }

        public override void Flush()
        {
        }

        private TextWriter? Target()
        {
            var capture = s_capture.Value;

            if (capture is null)
            {
                return null;
            }

            return _useError ? capture.ErrorWriter : capture.OutWriter;
        }
    }

    private sealed class CaptureConsole : IInteractiveConsole
    {
        public StringWriter OutWriter { get; } = new();

        public StringWriter ErrorWriter { get; } = new();

        public TextWriter Out => OutWriter;

        public TextWriter Error => ErrorWriter;

        public TextReader In => TextReader.Null;

        public bool IsOutputRedirected => true;

        public bool IsInputRedirected => true;

        public bool IsAnsiSupported => false;
    }
}
