using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace RunesHela;

/// <summary>
/// Minimal dependency-free Streamable HTTP transport for the MCP server.
/// </summary>
internal static class RunesHelaMcpHttpServer
{
    private const int MaxHeaderBytes = 64 * 1024;
    private const int MaxBodyBytes = 8 * 1024 * 1024;
    private static readonly TimeSpan s_shutdownTimeout = TimeSpan.FromSeconds(2);

    public static int Run(
        string manifestJson,
        string appName,
        string version,
        string host,
        int port,
        Func<string[], CancellationToken, ValueTask<int>> invoke,
        List<RunesHelaMcpServer.Resource> resources,
        CancellationToken cancellationToken)
    {
        return RunAsync(manifestJson, appName, version, host, port, invoke, resources, cancellationToken)
            .GetAwaiter()
            .GetResult();
    }

    private static async Task<int> RunAsync(
        string manifestJson,
        string appName,
        string version,
        string host,
        int port,
        Func<string[], CancellationToken, ValueTask<int>> invoke,
        List<RunesHelaMcpServer.Resource> resources,
        CancellationToken cancellationToken)
    {
        var address = ResolveAddress(host);

        if (address is null)
        {
            return RunesHelaErrors.InvalidValue("mcp", "host", host, "an IP address or 'localhost'", json: false);
        }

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

        var state = new HttpState(appName, version, invoke, tools, toolsElement, resources);
        RunesHelaMcpServer.ParseManifestPrompts(manifest, state.Prompts, state.PromptIndex);
        var listener = new TcpListener(address, port);

        try
        {
            listener.Start();
        }
        catch (SocketException exception)
        {
            RunesHelaConsole.Current.Error.WriteLine("Error: " + exception.Message);
            return RunesHelaExitCode.Failure;
        }

        var bound = (IPEndPoint)listener.LocalEndpoint;
        RunesHelaConsole.Current.Error.WriteLine(
            "MCP Streamable HTTP server listening on http://" + FormatHost(address) + ":" + bound.Port + "/mcp");

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            linked.Cancel();
        };
        var hooked = false;

        try
        {
            Console.CancelKeyPress += cancelHandler;
            hooked = true;
        }
        catch (NotSupportedException)
        {
        }

        using var consoleScope = RunesHelaMcpServer.ConsoleCaptureScope.Install();

        Action<string> listChangedHandler = method =>
        {
            _ = state.BroadcastAllAsync(RunesHelaMcpServer.BuildListChangedNotification(method));
        };
        Action<string> resourceUpdatedHandler = uri =>
        {
            _ = state.BroadcastResourceUpdatedAsync(
                uri,
                RunesHelaMcpServer.BuildResourceUpdatedNotification(uri));
        };
        RunesHelaMcpNotifications.ListChanged += listChangedHandler;
        RunesHelaMcpNotifications.ResourceUpdated += resourceUpdatedHandler;

        try
        {
            await AcceptLoopAsync(listener, state, linked.Token).ConfigureAwait(false);
        }
        finally
        {
            RunesHelaMcpNotifications.ListChanged -= listChangedHandler;
            RunesHelaMcpNotifications.ResourceUpdated -= resourceUpdatedHandler;

            try
            {
                listener.Stop();
            }
            catch (SocketException)
            {
            }
            catch (ObjectDisposedException)
            {
            }

            if (hooked)
            {
                Console.CancelKeyPress -= cancelHandler;
            }

            await state.WaitForConnectionsAsync(s_shutdownTimeout).ConfigureAwait(false);
            state.CancelAll();
        }

        return RunesHelaExitCode.Success;
    }

    private static async Task AcceptLoopAsync(TcpListener listener, HttpState state, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;

            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                continue;
            }

            state.Track(HandleConnectionAsync(client, state, cancellationToken));
        }
    }

    private static async Task HandleConnectionAsync(TcpClient client, HttpState state, CancellationToken cancellationToken)
    {
        using (client)
        {
            try
            {
                client.NoDelay = true;
                using var stream = client.GetStream();
                await HandleRequestAsync(stream, state, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (IOException)
            {
            }
            catch (SocketException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
        }
    }

    private static async Task HandleRequestAsync(Stream stream, HttpState state, CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];
        var headerStream = new MemoryStream();
        var headerEnd = -1;

        while (headerEnd < 0)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);

            if (read == 0)
            {
                return;
            }

            headerStream.Write(buffer, 0, read);

            if (headerStream.Length > MaxHeaderBytes)
            {
                await WriteResponseAsync(
                    stream,
                    431,
                    "Request Header Fields Too Large",
                    null,
                    string.Empty,
                    null,
                    cancellationToken).ConfigureAwait(false);
                return;
            }

            headerEnd = FindHeaderEnd(headerStream.GetBuffer(), (int)headerStream.Length);
        }

        var all = headerStream.ToArray();
        var headerText = Encoding.ASCII.GetString(all, 0, headerEnd);
        var bodyReader = new BodyReader(all, headerEnd + 4, stream);
        var lines = headerText.Split("\r\n");

        if (lines.Length == 0)
        {
            await SendBadRequestAsync(stream, cancellationToken).ConfigureAwait(false);
            return;
        }

        var requestLine = lines[0].Split(' ');

        if (requestLine.Length < 3)
        {
            await SendBadRequestAsync(stream, cancellationToken).ConfigureAwait(false);
            return;
        }

        var method = requestLine[0].ToUpperInvariant();
        var target = StripQuery(requestLine[1]);
        var headers = ParseHeaders(lines);

        if (headers.TryGetValue("Origin", out var origin) && !IsAllowedOrigin(origin))
        {
            await WriteJsonErrorAsync(
                stream,
                403,
                "Forbidden",
                null,
                -32600,
                "Origin not allowed: " + origin,
                null,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        if (!string.Equals(target, "/mcp", StringComparison.Ordinal) &&
            !string.Equals(target, "/", StringComparison.Ordinal))
        {
            await WriteResponseAsync(stream, 404, "Not Found", null, string.Empty, null, cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        if (headers.TryGetValue("MCP-Protocol-Version", out var protocolHeader) &&
            !RunesHelaMcpServer.IsSupportedProtocolVersion(protocolHeader.Trim()))
        {
            await WriteJsonErrorAsync(
                stream,
                400,
                "Bad Request",
                null,
                -32600,
                "Unsupported MCP-Protocol-Version: " + protocolHeader,
                null,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        string? sessionId = null;

        if (headers.TryGetValue("Mcp-Session-Id", out var sessionHeader) && sessionHeader.Trim().Length > 0)
        {
            sessionId = sessionHeader.Trim();

            if (!state.HasSession(sessionId))
            {
                await WriteJsonErrorAsync(
                    stream,
                    404,
                    "Not Found",
                    null,
                    -32600,
                    "Unknown MCP session.",
                    null,
                    cancellationToken).ConfigureAwait(false);
                return;
            }
        }

        if (string.Equals(method, "DELETE", StringComparison.Ordinal))
        {
            if (sessionId is null)
            {
                await WriteJsonErrorAsync(
                    stream,
                    400,
                    "Bad Request",
                    null,
                    -32600,
                    "Missing Mcp-Session-Id header.",
                    null,
                    cancellationToken).ConfigureAwait(false);
                return;
            }

            state.RemoveSession(sessionId);
            await WriteResponseAsync(stream, 204, "No Content", null, string.Empty, null, cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        if (string.Equals(method, "GET", StringComparison.Ordinal))
        {
            if (!headers.TryGetValue("Accept", out var getAccept) ||
                !getAccept.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase))
            {
                await WriteJsonErrorAsync(
                    stream,
                    406,
                    "Not Acceptable",
                    null,
                    -32600,
                    "Accept must include text/event-stream.",
                    null,
                    cancellationToken).ConfigureAwait(false);
                return;
            }

            await HandleSseStreamAsync(stream, state, sessionId, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (!string.Equals(method, "POST", StringComparison.Ordinal))
        {
            var allow = new Dictionary<string, string>(StringComparer.Ordinal) { ["Allow"] = "POST, DELETE" };
            await WriteResponseAsync(stream, 405, "Method Not Allowed", null, string.Empty, allow, cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        if (headers.TryGetValue("Content-Type", out var contentType) &&
            !contentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
        {
            await WriteJsonErrorAsync(
                stream,
                415,
                "Unsupported Media Type",
                null,
                -32600,
                "Content-Type must be application/json.",
                null,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        if (headers.TryGetValue("Accept", out var accept) && !AcceptsJsonOrSse(accept))
        {
            await WriteJsonErrorAsync(
                stream,
                406,
                "Not Acceptable",
                null,
                -32600,
                "Accept must include application/json or text/event-stream.",
                null,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        var preferSse = headers.TryGetValue("Accept", out var acceptHeader) && PrefersEventStream(acceptHeader);

        byte[] bodyBytes;

        try
        {
            if (headers.TryGetValue("Transfer-Encoding", out var transferEncoding) &&
                transferEncoding.Contains("chunked", StringComparison.OrdinalIgnoreCase))
            {
                bodyBytes = await ReadChunkedBodyAsync(bodyReader, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                var length = 0;

                if (headers.TryGetValue("Content-Length", out var contentLength) &&
                    (!int.TryParse(contentLength.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out length) ||
                     length < 0))
                {
                    await SendBadRequestAsync(stream, cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (length > MaxBodyBytes)
                {
                    await WriteJsonErrorAsync(
                        stream,
                        413,
                        "Payload Too Large",
                        null,
                        -32600,
                        "Request body is too large.",
                        null,
                        cancellationToken).ConfigureAwait(false);
                    return;
                }

                bodyBytes = await bodyReader.ReadExactAsync(length, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (InvalidOperationException)
        {
            await SendBadRequestAsync(stream, cancellationToken).ConfigureAwait(false);
            return;
        }

        JsonValue root;

        try
        {
            root = JsonParser.Parse(Encoding.UTF8.GetString(bodyBytes));
        }
        catch (JsonParseException)
        {
            await WriteJsonErrorAsync(
                stream,
                400,
                "Bad Request",
                null,
                -32700,
                "Parse error",
                null,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        if (root.Kind != JsonKind.Object)
        {
            await WriteJsonErrorAsync(
                stream,
                400,
                "Bad Request",
                null,
                -32600,
                "Invalid Request",
                null,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        JsonValue? id = null;

        if (root.TryGetProperty("id", out var idElement) && idElement.Kind != JsonKind.Null)
        {
            id = idElement;
        }

        if (!root.TryGetProperty("method", out var methodElement) || methodElement.Kind != JsonKind.String)
        {
            await WriteJsonErrorAsync(
                stream,
                400,
                "Bad Request",
                id,
                -32600,
                "Invalid Request",
                null,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        var rpcMethod = methodElement.Text;

        if (id is null)
        {
            if (string.Equals(rpcMethod, "notifications/cancelled", StringComparison.Ordinal))
            {
                state.Cancel(root, sessionId);
            }

            await WriteResponseAsync(stream, 202, "Accepted", null, string.Empty, null, cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        switch (rpcMethod)
        {
            case "initialize":
            {
                var result = RunesHelaMcpServer.BuildInitializeResult(
                    state.AppName,
                    state.Version,
                    state.Resources,
                    state.Prompts.Count > 0,
                    root);
                var newSessionId = Guid.NewGuid().ToString("N");
                state.AddSession(newSessionId);
                var extra = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["Mcp-Session-Id"] = newSessionId,
                };
                await WriteRpcAsync(
                    stream,
                    RunesHelaMcpServer.Result(id, result),
                    extra,
                    preferSse,
                    cancellationToken).ConfigureAwait(false);
                return;
            }

            case "ping":
                await WriteRpcAsync(
                    stream,
                    RunesHelaMcpServer.Result(id, "{}"),
                    null,
                    preferSse,
                    cancellationToken).ConfigureAwait(false);
                return;

            case "tools/list":
                await WriteRpcAsync(
                    stream,
                    RunesHelaMcpServer.Result(id, "{\"tools\":" + JsonWriter.ToJson(state.ToolsElement) + "}"),
                    null,
                    preferSse,
                    cancellationToken).ConfigureAwait(false);
                return;

            case "resources/list":
                await WriteRpcAsync(
                    stream,
                    RunesHelaMcpServer.Result(id, RunesHelaMcpServer.BuildResourceList(state.Resources)),
                    null,
                    preferSse,
                    cancellationToken).ConfigureAwait(false);
                return;

            case "resources/read":
                await WriteRpcAsync(
                    stream,
                    RunesHelaMcpServer.BuildResourceReadResponse(id, root, state.Resources),
                    null,
                    preferSse,
                    cancellationToken).ConfigureAwait(false);
                return;

            case "prompts/list":
                await WriteRpcAsync(
                    stream,
                    RunesHelaMcpServer.Result(id, RunesHelaMcpServer.BuildPromptsListResult(state.Prompts)),
                    null,
                    preferSse,
                    cancellationToken).ConfigureAwait(false);
                return;

            case "prompts/get":
                await WriteRpcAsync(
                    stream,
                    RunesHelaMcpServer.BuildPromptGetResponse(id, root, state.PromptIndex),
                    null,
                    preferSse,
                    cancellationToken).ConfigureAwait(false);
                return;

            case "resources/subscribe":
            case "resources/unsubscribe":
            {
                if (!RunesHelaMcpServer.TryGetSubscribedResourceUri(
                        root,
                        state.Resources,
                        out var uri,
                        out var code,
                        out var message))
                {
                    await WriteRpcErrorAsync(
                        stream,
                        id,
                        code,
                        message,
                        preferSse,
                        cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (string.Equals(rpcMethod, "resources/subscribe", StringComparison.Ordinal))
                {
                    state.Subscribe(sessionId, uri);
                }
                else
                {
                    state.Unsubscribe(sessionId, uri);
                }

                await WriteRpcAsync(
                    stream,
                    RunesHelaMcpServer.Result(id, "{}"),
                    null,
                    preferSse,
                    cancellationToken).ConfigureAwait(false);
                return;
            }

            case "logging/setLevel":
            {
                if (!RunesHelaMcpServer.TryGetLogLevel(root, out var level, out var levelError))
                {
                    await WriteRpcErrorAsync(
                        stream,
                        id,
                        -32602,
                        levelError!,
                        preferSse,
                        cancellationToken).ConfigureAwait(false);
                    return;
                }

                state.SetLogLevel(sessionId, level);
                await WriteRpcAsync(
                    stream,
                    RunesHelaMcpServer.Result(id, "{}"),
                    null,
                    preferSse,
                    cancellationToken).ConfigureAwait(false);
                return;
            }

            case "tools/call":
            {
                if (!RunesHelaMcpServer.TryGetToolCall(
                        root,
                        state.Tools,
                        out var toolName,
                        out var args,
                        out var error))
                {
                    await WriteRpcErrorAsync(
                        stream,
                        id,
                        -32602,
                        error!,
                        preferSse,
                        cancellationToken).ConfigureAwait(false);
                    return;
                }

                var pendingKey = BuildPendingKey(sessionId, RunesHelaMcpServer.Id(id));
                using var requestCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                state.RegisterPending(pendingKey, requestCts);
                var progressToken = RunesHelaMcpServer.TryGetProgressToken(root, out var token) ? token : null;
                SseConnection? sseConnection = null;

                if (preferSse)
                {
                    await WriteSseStartAsync(stream, null, keepAlive: false, cancellationToken).ConfigureAwait(false);
                    sseConnection = new SseConnection(stream);
                    await sseConnection.SendCommentAsync("accepted").ConfigureAwait(false);
                    state.RegisterSseConnection(sessionId, sseConnection);
                }

                var ambient = new McpNotificationContext
                {
                    GetLogLevel = () => state.GetLogLevel(sessionId),
                    ProgressToken = progressToken,
                    Send = message => state.BroadcastAsync(sessionId, message).GetAwaiter().GetResult(),
                };

                try
                {
                    if (progressToken is not null)
                    {
                        await state.BroadcastAsync(
                            sessionId,
                            RunesHelaMcpServer.BuildProgressNotification(progressToken, 0, 1, "started " + toolName))
                            .ConfigureAwait(false);
                    }

                    if (RunesHelaMcpServer.ShouldSendLog(state.GetLogLevel(sessionId), "info"))
                    {
                        await state.BroadcastAsync(
                            sessionId,
                            RunesHelaMcpServer.BuildLogNotification("info", "runeshela", "tools/call " + toolName + " started"))
                            .ConfigureAwait(false);
                    }

                    var previousAmbient = RunesHelaMcpAmbient.Current.Value;
                    RunesHelaMcpAmbient.Current.Value = ambient;

                    int exitCode;
                    string stdout;
                    string stderr;
                    var exitCodeValue = 0;

                    try
                    {
                        (exitCode, stdout, stderr) =
                            await RunesHelaMcpServer.ExecuteAsync(state.Invoke, args, requestCts.Token).ConfigureAwait(false);
                        exitCodeValue = exitCode;
                    }
                    finally
                    {
                        RunesHelaMcpAmbient.Current.Value = previousAmbient;
                    }

                    if (requestCts.Token.IsCancellationRequested)
                    {
                        if (sseConnection is not null)
                        {
                            await sseConnection.CloseAsync().ConfigureAwait(false);
                        }
                        else
                        {
                            await WriteResponseAsync(
                                stream,
                                202,
                                "Accepted",
                                null,
                                string.Empty,
                                null,
                                cancellationToken).ConfigureAwait(false);
                        }

                        return;
                    }

                    if (progressToken is not null && !ambient.ReportedProgress)
                    {
                        await state.BroadcastAsync(
                            sessionId,
                            RunesHelaMcpServer.BuildProgressNotification(
                                progressToken,
                                1,
                                1,
                                "completed " + toolName + " with exit code "
                                    + exitCodeValue.ToString(CultureInfo.InvariantCulture)))
                            .ConfigureAwait(false);
                    }

                    var completionLevel = exitCode == 0 ? "info" : "error";

                    if (RunesHelaMcpServer.ShouldSendLog(state.GetLogLevel(sessionId), completionLevel))
                    {
                        await state.BroadcastAsync(
                            sessionId,
                            RunesHelaMcpServer.BuildLogNotification(
                                completionLevel,
                                "runeshela",
                                "tools/call " + toolName + " completed with exit code "
                                    + exitCodeValue.ToString(CultureInfo.InvariantCulture)))
                            .ConfigureAwait(false);
                    }

                    var response = RunesHelaMcpServer.Result(
                        id,
                        RunesHelaMcpServer.BuildToolResult(stdout, stderr, exitCode));

                    if (sseConnection is not null)
                    {
                        await sseConnection.SendEventAsync(response).ConfigureAwait(false);
                        await sseConnection.CloseAsync().ConfigureAwait(false);
                    }
                    else
                    {
                        await WriteJsonAsync(stream, response, null, cancellationToken).ConfigureAwait(false);
                    }
                }
                finally
                {
                    if (sseConnection is not null)
                    {
                        state.UnregisterSseConnection(sessionId, sseConnection);
                    }

                    state.UnregisterPending(pendingKey, requestCts);
                }

                return;
            }

            default:
            {
                await WriteRpcErrorAsync(
                    stream,
                    id,
                    -32601,
                    "Method not found: " + rpcMethod,
                    preferSse,
                    cancellationToken).ConfigureAwait(false);
                return;
            }
        }
    }

    private static string BuildPendingKey(string? sessionId, string requestId)
    {
        return (sessionId ?? string.Empty) + "\u0000" + requestId;
    }

    private static IPAddress? ResolveAddress(string host)
    {
        var trimmed = host.Trim();

        if (trimmed.Length == 0 || string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return IPAddress.Loopback;
        }

        if (trimmed == "*" || string.Equals(trimmed, "any", StringComparison.OrdinalIgnoreCase))
        {
            return IPAddress.Any;
        }

        if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
        {
            trimmed = trimmed.Substring(1, trimmed.Length - 2);
        }

        return IPAddress.TryParse(trimmed, out var address) ? address : null;
    }

    private static string FormatHost(IPAddress address)
    {
        if (address.Equals(IPAddress.Any))
        {
            return "0.0.0.0";
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return "[" + address + "]";
        }

        return address.ToString();
    }

    private static int FindHeaderEnd(byte[] buffer, int length)
    {
        for (var i = 0; i + 3 < length; i++)
        {
            if (buffer[i] == '\r' &&
                buffer[i + 1] == '\n' &&
                buffer[i + 2] == '\r' &&
                buffer[i + 3] == '\n')
            {
                return i;
            }
        }

        return -1;
    }

    private static Dictionary<string, string> ParseHeaders(string[] lines)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            var colon = line.IndexOf(':');

            if (colon <= 0)
            {
                continue;
            }

            var name = line.Substring(0, colon).Trim();
            var value = line.Substring(colon + 1).Trim();

            if (headers.TryGetValue(name, out var existing))
            {
                headers[name] = existing + ", " + value;
            }
            else
            {
                headers[name] = value;
            }
        }

        return headers;
    }

    private static string StripQuery(string target)
    {
        var index = target.IndexOf('?');
        return index < 0 ? target : target.Substring(0, index);
    }

    private static bool IsAllowedOrigin(string origin)
    {
        if (string.IsNullOrWhiteSpace(origin) || string.Equals(origin, "null", StringComparison.Ordinal))
        {
            return false;
        }

        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri))
        {
            return false;
        }

        return uri.IsLoopback || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase);
    }

    private static bool AcceptsJsonOrSse(string accept)
    {
        if (string.IsNullOrWhiteSpace(accept))
        {
            return true;
        }

        return accept.Contains("application/json", StringComparison.OrdinalIgnoreCase) ||
               accept.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase) ||
               accept.Contains("*/*", StringComparison.Ordinal);
    }

    private static bool PrefersEventStream(string accept)
    {
        var sse = accept.IndexOf("text/event-stream", StringComparison.OrdinalIgnoreCase);

        if (sse < 0)
        {
            return false;
        }

        var json = accept.IndexOf("application/json", StringComparison.OrdinalIgnoreCase);
        return json < 0 || sse < json;
    }

    private static async Task HandleSseStreamAsync(
        Stream stream,
        HttpState state,
        string? sessionId,
        CancellationToken cancellationToken)
    {
        await WriteSseStartAsync(stream, null, keepAlive: true, cancellationToken).ConfigureAwait(false);
        var connection = new SseConnection(stream);

        if (!await connection.SendCommentAsync("connected").ConfigureAwait(false))
        {
            await connection.CloseAsync().ConfigureAwait(false);
            return;
        }

        var streamCts = state.RegisterSseStream(sessionId, connection);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, streamCts.Token);

        try
        {
            while (!linked.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(15), linked.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (!await connection.SendCommentAsync("keep-alive").ConfigureAwait(false))
                {
                    break;
                }
            }
        }
        finally
        {
            state.UnregisterSseStream(sessionId, streamCts, connection);
            await connection.CloseAsync().ConfigureAwait(false);
        }
    }

    private static Task WriteRpcAsync(
        Stream stream,
        string response,
        Dictionary<string, string>? extraHeaders,
        bool sse,
        CancellationToken cancellationToken)
    {
        if (!sse)
        {
            return WriteJsonAsync(stream, response, extraHeaders, cancellationToken);
        }

        return WriteSseSingleAsync(stream, response, extraHeaders, cancellationToken);
    }

    private static Task WriteRpcErrorAsync(
        Stream stream,
        JsonValue? id,
        int code,
        string message,
        bool sse,
        CancellationToken cancellationToken)
    {
        return WriteRpcAsync(
            stream,
            RunesHelaMcpServer.Error(id, code, message),
            null,
            sse,
            cancellationToken);
    }

    private static async Task WriteSseSingleAsync(
        Stream stream,
        string message,
        Dictionary<string, string>? extraHeaders,
        CancellationToken cancellationToken)
    {
        await WriteSseStartAsync(stream, extraHeaders, keepAlive: false, cancellationToken).ConfigureAwait(false);
        await WriteSseEventAsync(stream, message, cancellationToken).ConfigureAwait(false);
        await EndSseAsync(stream).ConfigureAwait(false);
    }

    private static async Task WriteSseStartAsync(
        Stream stream,
        Dictionary<string, string>? extraHeaders,
        bool keepAlive,
        CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        builder.Append("HTTP/1.1 200 OK\r\n");
        builder.Append("Content-Type: text/event-stream\r\n");
        builder.Append("Cache-Control: no-cache\r\n");
        builder.Append("Transfer-Encoding: chunked\r\n");
        builder.Append(keepAlive ? "Connection: keep-alive\r\n" : "Connection: close\r\n");

        if (extraHeaders is not null)
        {
            foreach (var header in extraHeaders)
            {
                builder.Append(header.Key).Append(": ").Append(header.Value).Append("\r\n");
            }
        }

        builder.Append("\r\n");
        var headerBytes = Encoding.ASCII.GetBytes(builder.ToString());
        await stream.WriteAsync(headerBytes.AsMemory(), cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteSseChunkAsync(Stream stream, string text, CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var prefix = Encoding.ASCII.GetBytes(bytes.Length.ToString("x", CultureInfo.InvariantCulture) + "\r\n");
        await stream.WriteAsync(prefix.AsMemory(), cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(bytes.AsMemory(), cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(new byte[] { (byte)'\r', (byte)'\n' }.AsMemory(), cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Task WriteSseEventAsync(Stream stream, string message, CancellationToken cancellationToken)
    {
        return WriteSseChunkAsync(stream, "event: message\ndata: " + message + "\n\n", cancellationToken);
    }

    private static async Task EndSseAsync(Stream stream)
    {
        try
        {
            var end = Encoding.ASCII.GetBytes("0\r\n\r\n");
            await stream.WriteAsync(end.AsMemory(), CancellationToken.None).ConfigureAwait(false);
            await stream.FlushAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private static async Task<byte[]> ReadChunkedBodyAsync(BodyReader reader, CancellationToken cancellationToken)
    {
        var body = new MemoryStream();

        while (true)
        {
            var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            var semicolon = line.IndexOf(';');

            if (semicolon >= 0)
            {
                line = line.Substring(0, semicolon);
            }

            line = line.Trim();

            if (line.Length == 0 ||
                !int.TryParse(line, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var size) ||
                size < 0)
            {
                throw new InvalidOperationException("Invalid chunk size.");
            }

            if (size == 0)
            {
                while (true)
                {
                    var trailer = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);

                    if (trailer.Length == 0)
                    {
                        break;
                    }
                }

                break;
            }

            if (body.Length + size > MaxBodyBytes)
            {
                throw new InvalidOperationException("Request body is too large.");
            }

            var chunk = await reader.ReadExactAsync(size, cancellationToken).ConfigureAwait(false);
            body.Write(chunk, 0, chunk.Length);
            await reader.ReadExactAsync(2, cancellationToken).ConfigureAwait(false);
        }

        return body.ToArray();
    }

    private static Task SendBadRequestAsync(Stream stream, CancellationToken cancellationToken)
    {
        return WriteJsonErrorAsync(stream, 400, "Bad Request", null, -32600, "Invalid Request", null, cancellationToken);
    }

    private static Task WriteJsonErrorAsync(
        Stream stream,
        int status,
        string reason,
        JsonValue? id,
        int code,
        string message,
        Dictionary<string, string>? extraHeaders,
        CancellationToken cancellationToken)
    {
        return WriteResponseAsync(
            stream,
            status,
            reason,
            "application/json; charset=utf-8",
            RunesHelaMcpServer.Error(id, code, message),
            extraHeaders,
            cancellationToken);
    }

    private static Task WriteJsonAsync(
        Stream stream,
        string body,
        Dictionary<string, string>? extraHeaders,
        CancellationToken cancellationToken)
    {
        return WriteResponseAsync(
            stream,
            200,
            "OK",
            "application/json; charset=utf-8",
            body,
            extraHeaders,
            cancellationToken);
    }

    private static async Task WriteResponseAsync(
        Stream stream,
        int status,
        string reason,
        string? contentType,
        string body,
        Dictionary<string, string>? extraHeaders,
        CancellationToken cancellationToken)
    {
        var bodyBytes = body.Length == 0 ? Array.Empty<byte>() : Encoding.UTF8.GetBytes(body);
        var builder = new StringBuilder();
        builder.Append("HTTP/1.1 ").Append(status).Append(' ').Append(reason).Append("\r\n");

        if (!string.IsNullOrEmpty(contentType))
        {
            builder.Append("Content-Type: ").Append(contentType).Append("\r\n");
        }

        builder.Append("Content-Length: ").Append(bodyBytes.Length).Append("\r\n");
        builder.Append("Connection: close\r\n");

        if (extraHeaders is not null)
        {
            foreach (var header in extraHeaders)
            {
                builder.Append(header.Key).Append(": ").Append(header.Value).Append("\r\n");
            }
        }

        builder.Append("\r\n");
        var headerBytes = Encoding.ASCII.GetBytes(builder.ToString());

        try
        {
            await stream.WriteAsync(headerBytes.AsMemory(), cancellationToken).ConfigureAwait(false);

            if (bodyBytes.Length > 0)
            {
                await stream.WriteAsync(bodyBytes.AsMemory(), cancellationToken).ConfigureAwait(false);
            }

            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (OperationCanceledException)
        {
        }
    }

    private sealed class HttpState
    {
        private readonly object _pendingLock = new();
        private readonly Dictionary<string, CancellationTokenSource> _pending = new(StringComparer.Ordinal);
        private readonly object _sessionsLock = new();
        private readonly HashSet<string> _sessions = new(StringComparer.Ordinal);
        private readonly object _connectionsLock = new();
        private readonly List<Task> _connections = new();
        private readonly object _streamsLock = new();
        private readonly Dictionary<string, List<CancellationTokenSource>> _sseStreams = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<SseConnection>> _sseConnections = new(StringComparer.Ordinal);
        private readonly object _logLevelsLock = new();
        private readonly Dictionary<string, string> _logLevels = new(StringComparer.Ordinal);
        private readonly object _subscriptionsLock = new();
        private readonly Dictionary<string, HashSet<string>> _subscriptions = new(StringComparer.Ordinal);

        public HttpState(
            string appName,
            string version,
            Func<string[], CancellationToken, ValueTask<int>> invoke,
            Dictionary<string, JsonValue> tools,
            JsonValue toolsElement,
            List<RunesHelaMcpServer.Resource> resources)
        {
            AppName = appName;
            Version = version;
            Invoke = invoke;
            Tools = tools;
            ToolsElement = toolsElement;
            Resources = resources;
        }

        public string AppName { get; }

        public string Version { get; }

        public Func<string[], CancellationToken, ValueTask<int>> Invoke { get; }

        public Dictionary<string, JsonValue> Tools { get; }

        public JsonValue ToolsElement { get; }

        public List<RunesHelaMcpServer.Resource> Resources { get; }

        public List<JsonValue> Prompts { get; } = new();

        public Dictionary<string, JsonValue> PromptIndex { get; } = new(StringComparer.Ordinal);

        public void Track(Task task)
        {
            lock (_connectionsLock)
            {
                for (var i = _connections.Count - 1; i >= 0; i--)
                {
                    if (_connections[i].IsCompleted)
                    {
                        _connections.RemoveAt(i);
                    }
                }

                _connections.Add(task);
            }
        }

        public async Task WaitForConnectionsAsync(TimeSpan timeout)
        {
            Task[] snapshot;

            lock (_connectionsLock)
            {
                snapshot = _connections.ToArray();
            }

            if (snapshot.Length == 0)
            {
                return;
            }

            var all = Task.WhenAll(snapshot);
            await Task.WhenAny(all, Task.Delay(timeout)).ConfigureAwait(false);
        }

        public bool HasSession(string sessionId)
        {
            lock (_sessionsLock)
            {
                return _sessions.Contains(sessionId);
            }
        }

        public void AddSession(string sessionId)
        {
            lock (_sessionsLock)
            {
                _sessions.Add(sessionId);
            }
        }

        public void RemoveSession(string sessionId)
        {
            lock (_sessionsLock)
            {
                _sessions.Remove(sessionId);
            }

            List<CancellationTokenSource> toCancel = new();

            lock (_pendingLock)
            {
                var prefix = sessionId + "\u0000";

                foreach (var pair in _pending)
                {
                    if (pair.Key.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        toCancel.Add(pair.Value);
                    }
                }
            }

            foreach (var cts in toCancel)
            {
                try
                {
                    cts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                }
            }

            CancelSseStreams(sessionId);

            lock (_subscriptionsLock)
            {
                _subscriptions.Remove(sessionId);
            }
        }

        public void Subscribe(string? sessionId, string uri)
        {
            lock (_subscriptionsLock)
            {
                var key = sessionId ?? string.Empty;

                if (!_subscriptions.TryGetValue(key, out var set))
                {
                    set = new HashSet<string>(StringComparer.Ordinal);
                    _subscriptions[key] = set;
                }

                set.Add(uri);
            }
        }

        public void Unsubscribe(string? sessionId, string uri)
        {
            lock (_subscriptionsLock)
            {
                var key = sessionId ?? string.Empty;

                if (_subscriptions.TryGetValue(key, out var set))
                {
                    set.Remove(uri);

                    if (set.Count == 0)
                    {
                        _subscriptions.Remove(key);
                    }
                }
            }
        }

        public async Task BroadcastResourceUpdatedAsync(string uri, string message)
        {
            List<string> keys = new();

            lock (_subscriptionsLock)
            {
                foreach (var pair in _subscriptions)
                {
                    if (pair.Value.Contains(uri))
                    {
                        keys.Add(pair.Key);
                    }
                }
            }

            if (keys.Count == 0)
            {
                return;
            }

            List<SseConnection> connections = new();

            lock (_streamsLock)
            {
                foreach (var key in keys)
                {
                    if (_sseConnections.TryGetValue(key, out var list))
                    {
                        connections.AddRange(list);
                    }
                }
            }

            foreach (var connection in connections)
            {
                await connection.SendEventAsync(message).ConfigureAwait(false);
            }
        }

        public CancellationTokenSource RegisterSseStream(string? sessionId, SseConnection connection)
        {
            var cts = new CancellationTokenSource();
            var key = sessionId ?? string.Empty;

            lock (_streamsLock)
            {
                if (!_sseStreams.TryGetValue(key, out var list))
                {
                    list = new List<CancellationTokenSource>();
                    _sseStreams[key] = list;
                }

                list.Add(cts);
                RegisterConnectionLocked(key, connection);
            }

            return cts;
        }

        public void UnregisterSseStream(string? sessionId, CancellationTokenSource cts, SseConnection connection)
        {
            var key = sessionId ?? string.Empty;

            lock (_streamsLock)
            {
                if (_sseStreams.TryGetValue(key, out var list))
                {
                    list.Remove(cts);

                    if (list.Count == 0)
                    {
                        _sseStreams.Remove(key);
                    }
                }

                UnregisterConnectionLocked(key, connection);
            }

            cts.Dispose();
        }

        public void RegisterSseConnection(string? sessionId, SseConnection connection)
        {
            var key = sessionId ?? string.Empty;

            lock (_streamsLock)
            {
                RegisterConnectionLocked(key, connection);
            }
        }

        public void UnregisterSseConnection(string? sessionId, SseConnection connection)
        {
            var key = sessionId ?? string.Empty;

            lock (_streamsLock)
            {
                UnregisterConnectionLocked(key, connection);
            }
        }

        public async Task BroadcastAsync(string? sessionId, string message)
        {
            var key = sessionId ?? string.Empty;
            List<SseConnection> connections;

            lock (_streamsLock)
            {
                if (!_sseConnections.TryGetValue(key, out var list))
                {
                    return;
                }

                connections = new List<SseConnection>(list);
            }

            foreach (var connection in connections)
            {
                await connection.SendEventAsync(message).ConfigureAwait(false);
            }
        }

        public async Task BroadcastAllAsync(string message)
        {
            List<SseConnection> connections;

            lock (_streamsLock)
            {
                connections = new List<SseConnection>();

                foreach (var list in _sseConnections.Values)
                {
                    connections.AddRange(list);
                }
            }

            foreach (var connection in connections)
            {
                await connection.SendEventAsync(message).ConfigureAwait(false);
            }
        }

        public void SetLogLevel(string? sessionId, string level)
        {
            lock (_logLevelsLock)
            {
                _logLevels[sessionId ?? string.Empty] = level;
            }
        }

        public string? GetLogLevel(string? sessionId)
        {
            lock (_logLevelsLock)
            {
                return _logLevels.TryGetValue(sessionId ?? string.Empty, out var level) ? level : null;
            }
        }

        private void RegisterConnectionLocked(string key, SseConnection connection)
        {
            if (!_sseConnections.TryGetValue(key, out var list))
            {
                list = new List<SseConnection>();
                _sseConnections[key] = list;
            }

            list.Add(connection);
        }

        private void UnregisterConnectionLocked(string key, SseConnection connection)
        {
            if (_sseConnections.TryGetValue(key, out var list))
            {
                list.Remove(connection);

                if (list.Count == 0)
                {
                    _sseConnections.Remove(key);
                }
            }
        }

        public void CancelSseStreams(string? sessionId)
        {
            var key = sessionId ?? string.Empty;
            List<CancellationTokenSource> toCancel;

            lock (_streamsLock)
            {
                if (!_sseStreams.TryGetValue(key, out var list))
                {
                    return;
                }

                toCancel = new List<CancellationTokenSource>(list);
                _sseStreams.Remove(key);
            }

            foreach (var cts in toCancel)
            {
                try
                {
                    cts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                }
            }
        }

        public void RegisterPending(string key, CancellationTokenSource cts)
        {
            lock (_pendingLock)
            {
                _pending[key] = cts;
            }
        }

        public void UnregisterPending(string key, CancellationTokenSource cts)
        {
            lock (_pendingLock)
            {
                if (_pending.TryGetValue(key, out var current) && ReferenceEquals(current, cts))
                {
                    _pending.Remove(key);
                }
            }
        }

        public void Cancel(JsonValue root, string? sessionId)
        {
            if (!root.TryGetProperty("params", out var parameters) ||
                parameters.Kind != JsonKind.Object ||
                !parameters.TryGetProperty("requestId", out var requestId) ||
                requestId.Kind == JsonKind.Null)
            {
                return;
            }

            var key = BuildPendingKey(sessionId, RunesHelaMcpServer.Id(requestId));
            CancellationTokenSource? cts;

            lock (_pendingLock)
            {
                _pending.TryGetValue(key, out cts);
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

        public void CancelAll()
        {
            List<CancellationTokenSource> toCancel;

            lock (_pendingLock)
            {
                toCancel = new List<CancellationTokenSource>(_pending.Values);
            }

            foreach (var cts in toCancel)
            {
                try
                {
                    cts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                }
            }

            List<CancellationTokenSource> streams;

            lock (_streamsLock)
            {
                streams = new List<CancellationTokenSource>();

                foreach (var list in _sseStreams.Values)
                {
                    streams.AddRange(list);
                }

                _sseStreams.Clear();
            }

            foreach (var cts in streams)
            {
                try
                {
                    cts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                }
            }
        }
    }

    private sealed class SseConnection
    {
        private readonly Stream _stream;
        private readonly SemaphoreSlim _lock = new(1, 1);

        public SseConnection(Stream stream)
        {
            _stream = stream;
        }

        public Task<bool> SendCommentAsync(string comment)
        {
            return SendChunkAsync(": " + comment + "\n\n");
        }

        public Task<bool> SendEventAsync(string message)
        {
            return SendChunkAsync("event: message\ndata: " + message + "\n\n");
        }

        public async Task CloseAsync()
        {
            var acquired = false;

            try
            {
                await _lock.WaitAsync().ConfigureAwait(false);
                acquired = true;
                await EndSseAsync(_stream).ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
            }
            finally
            {
                if (acquired)
                {
                    _lock.Release();
                }
            }
        }

        private async Task<bool> SendChunkAsync(string chunk)
        {
            var acquired = false;

            try
            {
                await _lock.WaitAsync().ConfigureAwait(false);
                acquired = true;
                await WriteSseChunkAsync(_stream, chunk, CancellationToken.None).ConfigureAwait(false);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            finally
            {
                if (acquired)
                {
                    _lock.Release();
                }
            }
        }
    }

    private sealed class BodyReader
    {
        private readonly byte[] _buffer;
        private readonly Stream _stream;
        private int _offset;

        public BodyReader(byte[] buffer, int offset, Stream stream)
        {
            _buffer = buffer;
            _offset = offset;
            _stream = stream;
        }

        public async Task<byte[]> ReadExactAsync(int count, CancellationToken cancellationToken)
        {
            if (count == 0)
            {
                return Array.Empty<byte>();
            }

            var result = new byte[count];
            var written = 0;

            while (written < count)
            {
                if (_offset < _buffer.Length)
                {
                    var take = Math.Min(count - written, _buffer.Length - _offset);
                    Buffer.BlockCopy(_buffer, _offset, result, written, take);
                    _offset += take;
                    written += take;
                    continue;
                }

                var read = await _stream.ReadAsync(result.AsMemory(written, count - written), cancellationToken)
                    .ConfigureAwait(false);

                if (read == 0)
                {
                    throw new InvalidOperationException("Unexpected end of request body.");
                }

                written += read;
            }

            return result;
        }

        public async Task<string> ReadLineAsync(CancellationToken cancellationToken)
        {
            var bytes = new List<byte>();

            while (true)
            {
                int value;

                if (_offset < _buffer.Length)
                {
                    value = _buffer[_offset++];
                }
                else
                {
                    var single = new byte[1];
                    var read = await _stream.ReadAsync(single.AsMemory(0, 1), cancellationToken).ConfigureAwait(false);

                    if (read == 0)
                    {
                        throw new InvalidOperationException("Unexpected end of chunked body.");
                    }

                    value = single[0];
                }

                if (value == '\n')
                {
                    break;
                }

                if (value != '\r')
                {
                    bytes.Add((byte)value);
                }

                if (bytes.Count > 1024)
                {
                    throw new InvalidOperationException("Chunk header is too long.");
                }
            }

            return Encoding.ASCII.GetString(bytes.ToArray());
        }
    }
}
