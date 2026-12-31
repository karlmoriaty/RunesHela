using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Xunit;

namespace RunesHela.Integration.Tests;

[Collection("console")]
public sealed class HttpMcpTests
{
    [Fact]
    public async Task HttpInitializeCreatesSessionAndNegotiatesProtocol()
    {
        var (cts, serverTask, client, url) = await StartServerAsync();

        try
        {
            using var initResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05"}}""");

            Assert.Equal(HttpStatusCode.OK, initResponse.StatusCode);
            Assert.Equal("application/json", initResponse.Content.Headers.ContentType?.MediaType);
            var sessionId = Assert.Single(initResponse.Headers.GetValues("Mcp-Session-Id"));
            Assert.False(string.IsNullOrEmpty(sessionId));

            var init = await ReadJsonAsync(initResponse);
            Assert.Equal("2024-11-05", init.GetProperty("result").GetProperty("protocolVersion").GetString());
            Assert.True(init.GetProperty("result").GetProperty("capabilities").TryGetProperty("tools", out _));
            Assert.True(init.GetProperty("result").GetProperty("capabilities").TryGetProperty("resources", out _));
            Assert.True(init.GetProperty("result").GetProperty("capabilities").TryGetProperty("prompts", out _));

            using var latestResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":9,"method":"initialize","params":{"protocolVersion":"2099-01-01"}}""");

            var latest = await ReadJsonAsync(latestResponse);
            Assert.Equal("2025-06-18", latest.GetProperty("result").GetProperty("protocolVersion").GetString());

            using var listResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":2,"method":"tools/list"}""",
                sessionId: sessionId,
                protocolVersion: "2024-11-05");

            Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
            var list = await ReadJsonAsync(listResponse);
            Assert.Contains(
                list.GetProperty("result").GetProperty("tools").EnumerateArray(),
                static tool => tool.GetProperty("name").GetString() == "greet");

            using var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, url);
            deleteRequest.Headers.TryAddWithoutValidation("Mcp-Session-Id", sessionId);
            using var deleteResponse = await client.SendAsync(deleteRequest);
            Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

            using var afterDelete = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":3,"method":"ping"}""",
                sessionId: sessionId);
            Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
        }
        finally
        {
            await StopServerAsync(cts, serverTask, client);
        }
    }

    [Fact]
    public async Task HttpToolCallNotificationsResourcesAndErrors()
    {
        var (cts, serverTask, client, url) = await StartServerAsync();

        try
        {
            using var callResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"greet","arguments":{"name":"Ada","count":2}}}""");

            Assert.Equal(HttpStatusCode.OK, callResponse.StatusCode);

            var call = await ReadJsonAsync(callResponse);
            var result = call.GetProperty("result");

            Assert.False(result.GetProperty("isError").GetBoolean());
            var text = result.GetProperty("content")[0].GetProperty("text").GetString()!.Replace("\r\n", "\n");
            Assert.Contains("Hello, Ada!\nHello, Ada!", text);
            Assert.Equal(0, result.GetProperty("structuredContent").GetProperty("exitCode").GetInt32());

            using var notifyResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","method":"notifications/initialized"}""");

            Assert.Equal(HttpStatusCode.Accepted, notifyResponse.StatusCode);
            Assert.Equal(string.Empty, await notifyResponse.Content.ReadAsStringAsync());

            using var resourceResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":2,"method":"resources/read","params":{"uri":"runeshela://describe"}}""");

            var resource = await ReadJsonAsync(resourceResponse);
            Assert.Contains(
                "\"kind\":\"describe\"",
                resource.GetProperty("result").GetProperty("contents")[0].GetProperty("text").GetString());

            using var unknownMethod = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":3,"method":"nope"}""");

            Assert.Equal(HttpStatusCode.OK, unknownMethod.StatusCode);
            var unknownBody = await ReadJsonAsync(unknownMethod);
            Assert.Equal(-32601, unknownBody.GetProperty("error").GetProperty("code").GetInt32());

            using var unknownTool = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"nope","arguments":{}}}""");

            Assert.Equal(HttpStatusCode.OK, unknownTool.StatusCode);
            var unknownToolBody = await ReadJsonAsync(unknownTool);
            Assert.Equal(-32602, unknownToolBody.GetProperty("error").GetProperty("code").GetInt32());

            using var badJson = await PostAsync(client, url, "not-json");

            Assert.Equal(HttpStatusCode.BadRequest, badJson.StatusCode);
            var badJsonBody = await ReadJsonAsync(badJson);
            Assert.Equal(-32700, badJsonBody.GetProperty("error").GetProperty("code").GetInt32());

            using var chunked = await PostChunkedAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":5,"method":"ping"}""");

            Assert.Equal(HttpStatusCode.OK, chunked.StatusCode);
            var chunkedBody = await ReadJsonAsync(chunked);
            Assert.Equal(5, chunkedBody.GetProperty("id").GetInt32());
        }
        finally
        {
            await StopServerAsync(cts, serverTask, client);
        }
    }

    [Fact]
    public async Task HttpPromptsListAndGet()
    {
        var (cts, serverTask, client, url) = await StartServerAsync();

        try
        {
            using var listResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"prompts/list"}""");

            Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
            var list = await ReadJsonAsync(listResponse);
            Assert.Contains(
                list.GetProperty("result").GetProperty("prompts").EnumerateArray(),
                static prompt => prompt.GetProperty("name").GetString() == "greet");

            using var getResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":2,"method":"prompts/get","params":{"name":"greet","arguments":{"request":"say hi"}}}""");

            Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
            var get = await ReadJsonAsync(getResponse);
            var text = get.GetProperty("result")
                .GetProperty("messages")[0]
                .GetProperty("content")
                .GetProperty("text")
                .GetString()!;

            Assert.Contains("Usage: RunesHela.Integration.Tests greet", text);
            Assert.Contains("User request: say hi", text);

            using var unknownResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":3,"method":"prompts/get","params":{"name":"nope"}}""");

            var unknown = await ReadJsonAsync(unknownResponse);
            Assert.Equal(-32602, unknown.GetProperty("error").GetProperty("code").GetInt32());
        }
        finally
        {
            await StopServerAsync(cts, serverTask, client);
        }
    }

    [Fact]
    public async Task HttpNotificationsFlowToSseStream()
    {
        var (cts, serverTask, client, url) = await StartServerAsync();

        try
        {
            using var initResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}""");
            var sessionId = Assert.Single(initResponse.Headers.GetValues("Mcp-Session-Id"));

            using var sseRequest = new HttpRequestMessage(HttpMethod.Get, url);
            sseRequest.Headers.TryAddWithoutValidation("Accept", "text/event-stream");
            sseRequest.Headers.TryAddWithoutValidation("Mcp-Session-Id", sessionId);
            using var sseResponse = await client.SendAsync(sseRequest, HttpCompletionOption.ResponseHeadersRead);
            Assert.Equal(HttpStatusCode.OK, sseResponse.StatusCode);

            await using var stream = await sseResponse.Content.ReadAsStreamAsync();
            using var reader = new StreamReader(stream);

            using var setLevel = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":2,"method":"logging/setLevel","params":{"level":"info"}}""",
                sessionId: sessionId);
            Assert.Equal(HttpStatusCode.OK, setLevel.StatusCode);

            using var callResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"greet","arguments":{"name":"Ada"},"_meta":{"progressToken":"p1"}}}""",
                sessionId: sessionId);
            Assert.Equal(HttpStatusCode.OK, callResponse.StatusCode);

            var timeout = TimeSpan.FromSeconds(5);
            var notifications = new List<JsonElement>();

            for (var i = 0; i < 4; i++)
            {
                using var document = JsonDocument.Parse(await ReadSseDataLineAsync(reader, timeout));
                notifications.Add(document.RootElement.Clone());
            }

            var progress = notifications
                .Where(static message => message.TryGetProperty("method", out var method)
                    && method.GetString() == "notifications/progress")
                .ToArray();
            var logs = notifications
                .Where(static message => message.TryGetProperty("method", out var method)
                    && method.GetString() == "notifications/message")
                .ToArray();

            Assert.Equal(2, progress.Length);
            Assert.Equal(0, progress[0].GetProperty("params").GetProperty("progress").GetInt32());
            Assert.Equal(1, progress[1].GetProperty("params").GetProperty("progress").GetInt32());
            Assert.Equal("p1", progress[0].GetProperty("params").GetProperty("progressToken").GetString());
            Assert.Equal(2, logs.Length);
            Assert.Contains(
                logs,
                static log => log.GetProperty("params").GetProperty("data").GetString()!.Contains("tools/call greet started"));

            using var notifyResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"notify","arguments":{}}}""",
                sessionId: sessionId);
            Assert.Equal(HttpStatusCode.OK, notifyResponse.StatusCode);

            var listChanged = new List<string>();

            for (var attempt = 0; attempt < 6 && listChanged.Count < 3; attempt++)
            {
                using var document = JsonDocument.Parse(await ReadSseDataLineAsync(reader, timeout));

                if (document.RootElement.TryGetProperty("method", out var method) &&
                    method.GetString()!.EndsWith("/list_changed", StringComparison.Ordinal))
                {
                    listChanged.Add(method.GetString()!);
                }
            }

            Assert.Contains("notifications/tools/list_changed", listChanged);
            Assert.Contains("notifications/resources/list_changed", listChanged);
            Assert.Contains("notifications/prompts/list_changed", listChanged);
        }
        finally
        {
            await StopServerAsync(cts, serverTask, client);
        }
    }

    [Fact]
    public async Task HttpResourceSubscriptionFiltersUpdates()
    {
        var (cts, serverTask, client, url) = await StartServerAsync();

        try
        {
            using var initResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}""");
            var sessionId = Assert.Single(initResponse.Headers.GetValues("Mcp-Session-Id"));

            using var sseRequest = new HttpRequestMessage(HttpMethod.Get, url);
            sseRequest.Headers.TryAddWithoutValidation("Accept", "text/event-stream");
            sseRequest.Headers.TryAddWithoutValidation("Mcp-Session-Id", sessionId);
            using var sseResponse = await client.SendAsync(sseRequest, HttpCompletionOption.ResponseHeadersRead);
            Assert.Equal(HttpStatusCode.OK, sseResponse.StatusCode);

            await using var stream = await sseResponse.Content.ReadAsStreamAsync();
            using var reader = new StreamReader(stream);

            using var subscribe = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":2,"method":"resources/subscribe","params":{"uri":"runeshela://describe"}}""",
                sessionId: sessionId);
            Assert.Equal(HttpStatusCode.OK, subscribe.StatusCode);

            using var notifyResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"notify","arguments":{}}}""",
                sessionId: sessionId);
            Assert.Equal(HttpStatusCode.OK, notifyResponse.StatusCode);

            var timeout = TimeSpan.FromSeconds(5);
            var messages = new List<JsonElement>();

            for (var i = 0; i < 4; i++)
            {
                using var document = JsonDocument.Parse(await ReadSseDataLineAsync(reader, timeout));
                messages.Add(document.RootElement.Clone());
            }

            var updated = messages
                .Where(static message => message.TryGetProperty("method", out var method)
                    && method.GetString() == "notifications/resources/updated")
                .Select(static message => message.GetProperty("params").GetProperty("uri").GetString())
                .ToArray();

            Assert.Equal(new[] { "runeshela://describe" }, updated);
        }
        finally
        {
            await StopServerAsync(cts, serverTask, client);
        }
    }

    [Fact]
    public async Task HttpCustomLogAndProgressApis()
    {
        var (cts, serverTask, client, url) = await StartServerAsync();

        try
        {
            using var initResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}""");
            var sessionId = Assert.Single(initResponse.Headers.GetValues("Mcp-Session-Id"));

            using var sseRequest = new HttpRequestMessage(HttpMethod.Get, url);
            sseRequest.Headers.TryAddWithoutValidation("Accept", "text/event-stream");
            sseRequest.Headers.TryAddWithoutValidation("Mcp-Session-Id", sessionId);
            using var sseResponse = await client.SendAsync(sseRequest, HttpCompletionOption.ResponseHeadersRead);
            Assert.Equal(HttpStatusCode.OK, sseResponse.StatusCode);

            await using var stream = await sseResponse.Content.ReadAsStreamAsync();
            using var reader = new StreamReader(stream);

            using var setLevel = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":2,"method":"logging/setLevel","params":{"level":"info"}}""",
                sessionId: sessionId);
            Assert.Equal(HttpStatusCode.OK, setLevel.StatusCode);

            using var progressResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"progress","arguments":{},"_meta":{"progressToken":"http-custom"}}}""",
                sessionId: sessionId);
            Assert.Equal(HttpStatusCode.OK, progressResponse.StatusCode);

            var timeout = TimeSpan.FromSeconds(5);
            var messages = new List<JsonElement>();

            for (var i = 0; i < 6; i++)
            {
                using var document = JsonDocument.Parse(await ReadSseDataLineAsync(reader, timeout));
                messages.Add(document.RootElement.Clone());
            }

            var progress = messages
                .Where(static message => message.TryGetProperty("method", out var method)
                    && method.GetString() == "notifications/progress")
                .ToArray();

            Assert.Equal(4, progress.Length);
            Assert.Equal(
                new[] { (0, 1), (1, 3), (2, 3), (3, 3) },
                progress
                    .Select(static message => (
                        message.GetProperty("params").GetProperty("progress").GetInt32(),
                        message.GetProperty("params").GetProperty("total").GetInt32()))
                    .ToArray());

            var logs = messages
                .Where(static message => message.TryGetProperty("method", out var method)
                    && method.GetString() == "notifications/message")
                .ToArray();

            Assert.Equal(2, logs.Length);
            Assert.Contains(
                logs,
                static log => log.GetProperty("params").GetProperty("data").GetString()!.Contains("tools/call progress started"));
            Assert.Contains(
                logs,
                static log => log.GetProperty("params").GetProperty("data").GetString()!.Contains("tools/call progress completed with exit code 0"));
        }
        finally
        {
            await StopServerAsync(cts, serverTask, client);
        }
    }

    [Fact]
    public async Task HttpValidatesOriginHeadersAndMethods()
    {
        var (cts, serverTask, client, url) = await StartServerAsync();

        try
        {
            using var getResponse = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.NotAcceptable, getResponse.StatusCode);

            using var forbidden = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"ping"}""",
                origin: "https://evil.example");

            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

            using var allowedOrigin = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"ping"}""",
                origin: "http://localhost:3000");

            Assert.Equal(HttpStatusCode.OK, allowedOrigin.StatusCode);

            using var notAcceptable = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"ping"}""",
                accept: "text/plain");

            Assert.Equal(HttpStatusCode.NotAcceptable, notAcceptable.StatusCode);

            using var unsupportedMedia = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"ping"}""",
                contentType: "text/plain");

            Assert.Equal(HttpStatusCode.UnsupportedMediaType, unsupportedMedia.StatusCode);

            using var badProtocol = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"ping"}""",
                protocolVersion: "1999-01-01");

            Assert.Equal(HttpStatusCode.BadRequest, badProtocol.StatusCode);

            using var unknownSession = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"ping"}""",
                sessionId: "deadbeef");

            Assert.Equal(HttpStatusCode.NotFound, unknownSession.StatusCode);

            var otherUrl = url.Substring(0, url.Length - "/mcp".Length) + "/nope";
            using var notFound = await client.GetAsync(otherUrl);
            Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        }
        finally
        {
            await StopServerAsync(cts, serverTask, client);
        }
    }

    [Fact]
    public async Task HttpGetSseStreamSendsPrimingCommentAndClosesOnSessionDelete()
    {
        var (cts, serverTask, client, url) = await StartServerAsync();

        try
        {
            using var initResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}""");
            var sessionId = Assert.Single(initResponse.Headers.GetValues("Mcp-Session-Id"));

            using var sseRequest = new HttpRequestMessage(HttpMethod.Get, url);
            sseRequest.Headers.TryAddWithoutValidation("Accept", "text/event-stream");
            sseRequest.Headers.TryAddWithoutValidation("Mcp-Session-Id", sessionId);

            using var sseResponse = await client.SendAsync(sseRequest, HttpCompletionOption.ResponseHeadersRead);

            Assert.Equal(HttpStatusCode.OK, sseResponse.StatusCode);
            Assert.Equal("text/event-stream", sseResponse.Content.Headers.ContentType?.MediaType);
            Assert.Equal("no-cache", sseResponse.Headers.CacheControl?.ToString());

            await using var stream = await sseResponse.Content.ReadAsStreamAsync();
            using var reader = new StreamReader(stream);
            var firstLine = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(": connected", firstLine);

            using var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, url);
            deleteRequest.Headers.TryAddWithoutValidation("Mcp-Session-Id", sessionId);
            using var deleteResponse = await client.SendAsync(deleteRequest);
            Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

            var ended = false;

            for (var i = 0; i < 10 && !ended; i++)
            {
                var line = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));

                if (line is null)
                {
                    ended = true;
                }
            }

            Assert.True(ended);
        }
        finally
        {
            await StopServerAsync(cts, serverTask, client);
        }
    }

    [Fact]
    public async Task HttpPostRespondsWithSseWhenAcceptPrefersEventStream()
    {
        var (cts, serverTask, client, url) = await StartServerAsync();

        try
        {
            using var pingResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"ping"}""",
                accept: "text/event-stream");

            Assert.Equal(HttpStatusCode.OK, pingResponse.StatusCode);
            Assert.Equal("text/event-stream", pingResponse.Content.Headers.ContentType?.MediaType);

            var pingBody = await pingResponse.Content.ReadAsStringAsync();
            Assert.Contains("event: message", pingBody);

            using var pingDocument = JsonDocument.Parse(ReadSseData(pingBody));
            Assert.Equal(1, pingDocument.RootElement.GetProperty("id").GetInt32());
            Assert.True(pingDocument.RootElement.TryGetProperty("result", out _));

            using var callResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"greet","arguments":{"name":"Ada","count":2}}}""",
                accept: "text/event-stream");

            Assert.Equal(HttpStatusCode.OK, callResponse.StatusCode);
            Assert.Equal("text/event-stream", callResponse.Content.Headers.ContentType?.MediaType);

            var callBody = await callResponse.Content.ReadAsStringAsync();
            Assert.Contains(": accepted", callBody);
            Assert.Contains("event: message", callBody);

            using var callDocument = JsonDocument.Parse(ReadSseData(callBody));
            var text = callDocument.RootElement
                .GetProperty("result")
                .GetProperty("content")[0]
                .GetProperty("text")
                .GetString()!
                .Replace("\r\n", "\n");
            Assert.Contains("Hello, Ada!\nHello, Ada!", text);
        }
        finally
        {
            await StopServerAsync(cts, serverTask, client);
        }
    }

    [Fact]
    public async Task HttpSseToolCallCancellationClosesStreamWithoutResponseEvent()
    {
        SlowState.Started = false;
        SlowState.Canceled = false;
        var (cts, serverTask, client, url) = await StartServerAsync(new SimpleServiceProvider());

        try
        {
            using var initResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}""");
            var sessionId = Assert.Single(initResponse.Headers.GetValues("Mcp-Session-Id"));

            var callTask = PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"slow","arguments":{}}}""",
                sessionId: sessionId,
                accept: "text/event-stream");

            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);

            while (!SlowState.Started && DateTime.UtcNow < deadline)
            {
                await Task.Delay(10);
            }

            Assert.True(SlowState.Started);

            using var cancelResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":2,"reason":"test"}}""",
                sessionId: sessionId);

            Assert.Equal(HttpStatusCode.Accepted, cancelResponse.StatusCode);

            using var callResponse = await callTask.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(HttpStatusCode.OK, callResponse.StatusCode);
            Assert.Equal("text/event-stream", callResponse.Content.Headers.ContentType?.MediaType);

            var body = await callResponse.Content.ReadAsStringAsync();
            Assert.Contains(": accepted", body);
            Assert.DoesNotContain("event: message", body);
            Assert.DoesNotContain("data:", body);
            Assert.True(SlowState.Canceled);
        }
        finally
        {
            await StopServerAsync(cts, serverTask, client);
        }
    }

    [Fact]
    public async Task HttpConcurrentToolCallsAreIsolated()
    {
        ParallelState.Reset();
        var (cts, serverTask, client, url) = await StartServerAsync();

        try
        {
            var firstTask = PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"parallel","arguments":{"value":"one"}}}""");
            var secondTask = PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"parallel","arguments":{"value":"two"}}}""");

            using var first = await firstTask;
            using var second = await secondTask;

            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            Assert.Equal(2, ParallelState.MaxActive);

            var responses = new Dictionary<int, JsonElement>
            {
                [1] = await ReadJsonAsync(first),
                [2] = await ReadJsonAsync(second),
            };

            var one = responses[1].GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
            var two = responses[2].GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;

            Assert.Contains("begin=one", one);
            Assert.Contains("end=one", one);
            Assert.DoesNotContain("two", one);
            Assert.Contains("begin=two", two);
            Assert.Contains("end=two", two);
            Assert.DoesNotContain("one", two);
        }
        finally
        {
            await StopServerAsync(cts, serverTask, client);
        }
    }

    [Fact]
    public async Task HttpCancellationSuppressesResponse()
    {
        SlowState.Started = false;
        SlowState.Canceled = false;
        var (cts, serverTask, client, url) = await StartServerAsync(new SimpleServiceProvider());

        try
        {
            using var initResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}""");
            var sessionId = Assert.Single(initResponse.Headers.GetValues("Mcp-Session-Id"));

            var callTask = PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"slow","arguments":{}}}""",
                sessionId: sessionId);

            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);

            while (!SlowState.Started && DateTime.UtcNow < deadline)
            {
                await Task.Delay(10);
            }

            Assert.True(SlowState.Started);

            using var cancelResponse = await PostAsync(
                client,
                url,
                """{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":2,"reason":"test"}}""",
                sessionId: sessionId);

            Assert.Equal(HttpStatusCode.Accepted, cancelResponse.StatusCode);

            using var callResponse = await callTask.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(HttpStatusCode.Accepted, callResponse.StatusCode);
            Assert.Equal(string.Empty, await callResponse.Content.ReadAsStringAsync());
            Assert.True(SlowState.Canceled);
        }
        finally
        {
            await StopServerAsync(cts, serverTask, client);
        }
    }

    [Fact]
    public async Task HttpOptionsAndHelpAreValidated()
    {
        var help = await Cli.RunAsync(new[] { "mcp", "--help" });

        Assert.Equal(0, help.ExitCode);
        Assert.Contains("--http", help.Out);
        Assert.Contains("--host <HOST>", help.Out);
        Assert.Contains("--port <PORT>", help.Out);
        Assert.Contains("--url <URL>", help.Out);

        var conflict = await Cli.RunAsync(new[] { "mcp", "--http", "--stdio" });
        Assert.Equal(2, conflict.ExitCode);
        Assert.Contains("Option '--stdio' cannot be combined with '--http'.", conflict.NormalizedError);

        var installPrint = await Cli.RunAsync(new[] { "mcp", "--install", "--http", "--print" });
        Assert.Equal(0, installPrint.ExitCode);
        Assert.Contains("\"type\": \"http\"", installPrint.Out);
        Assert.Contains("http://127.0.0.1:3000/mcp", installPrint.Out);

        var invalidUrl = await Cli.RunAsync(new[] { "mcp", "--install", "--url", "ftp://example.com" });
        Assert.Equal(2, invalidUrl.ExitCode);
        Assert.Contains("Invalid value 'ftp://example.com' for option '--url'.", invalidUrl.NormalizedError);
        Assert.Contains("an absolute http or https URL", invalidUrl.NormalizedError);

        var missingUrl = await Cli.RunAsync(new[] { "mcp", "--install", "--url" });
        Assert.Equal(2, missingUrl.ExitCode);
        Assert.Contains("Option '--url' requires a value.", missingUrl.NormalizedError);

        var invalidPort = await Cli.RunAsync(new[] { "mcp", "--http", "--port", "99999" });
        Assert.Equal(2, invalidPort.ExitCode);
        Assert.Contains("Invalid value '99999' for option '--port'.", invalidPort.NormalizedError);
        Assert.Contains("a port between 0 and 65535", invalidPort.NormalizedError);

        var missingHost = await Cli.RunAsync(new[] { "mcp", "--http", "--host" });
        Assert.Equal(2, missingHost.ExitCode);
        Assert.Contains("Option '--host' requires a value.", missingHost.NormalizedError);

        var missingPort = await Cli.RunAsync(new[] { "mcp", "--port=" });
        Assert.Equal(2, missingPort.ExitCode);
        Assert.Contains("Option '--port' requires a value.", missingPort.NormalizedError);
    }

    private static async Task<(CancellationTokenSource Cts, Task<CliResult> ServerTask, HttpClient Client, string Url)> StartServerAsync(
        IServiceProvider? services = null)
    {
        var port = GetFreePort();
        var cts = new CancellationTokenSource();
        var serverTask = Task.Run(() => Cli.RunAsync(
            new[]
            {
                "mcp",
                "--http",
                "--host", "127.0.0.1",
                "--port", port.ToString(CultureInfo.InvariantCulture),
            },
            services: services,
            cancellationToken: cts.Token));
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        var url = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/mcp";
        await WaitUntilReadyAsync(client, url);
        return (cts, serverTask, client, url);
    }

    private static async Task StopServerAsync(CancellationTokenSource cts, Task<CliResult> serverTask, HttpClient client)
    {
        client.Dispose();
        cts.Cancel();

        var result = await serverTask.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(0, result.ExitCode);
        cts.Dispose();
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static async Task WaitUntilReadyAsync(HttpClient client, string url)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);

        while (DateTime.UtcNow < deadline)
        {
            try
            {
                using var response = await client.GetAsync(url);
                return;
            }
            catch (HttpRequestException)
            {
                await Task.Delay(25);
            }
            catch (TaskCanceledException)
            {
                await Task.Delay(25);
            }
        }

        throw new TimeoutException("The MCP HTTP server did not start in time.");
    }

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string url,
        string json,
        string? sessionId = null,
        string? protocolVersion = null,
        string? origin = null,
        string? accept = "application/json, text/event-stream",
        string? contentType = "application/json")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        if (contentType is not null && contentType != "application/json")
        {
            content.Headers.Remove("Content-Type");
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        request.Content = content;

        if (accept is not null)
        {
            request.Headers.TryAddWithoutValidation("Accept", accept);
        }

        if (sessionId is not null)
        {
            request.Headers.TryAddWithoutValidation("Mcp-Session-Id", sessionId);
        }

        if (protocolVersion is not null)
        {
            request.Headers.TryAddWithoutValidation("MCP-Protocol-Version", protocolVersion);
        }

        if (origin is not null)
        {
            request.Headers.TryAddWithoutValidation("Origin", origin);
        }

        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> PostChunkedAsync(HttpClient client, string url, string json)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new ChunkedJsonContent(json),
        };
        request.Headers.TryAddWithoutValidation("Accept", "application/json, text/event-stream");
        return await client.SendAsync(request);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    private static async Task<string> ReadSseDataLineAsync(StreamReader reader, TimeSpan timeout)
    {
        while (true)
        {
            var line = await reader.ReadLineAsync().WaitAsync(timeout);

            if (line is null)
            {
                throw new Xunit.Sdk.XunitException("The SSE stream ended unexpectedly.");
            }

            if (line.StartsWith("data: ", StringComparison.Ordinal))
            {
                return line.Substring(6);
            }
        }
    }

    private static string ReadSseData(string body)
    {
        foreach (var line in body.Replace("\r\n", "\n").Split('\n'))
        {
            if (line.StartsWith("data: ", StringComparison.Ordinal))
            {
                return line.Substring(6);
            }
        }

        throw new Xunit.Sdk.XunitException("No SSE data line was found.");
    }

    private sealed class ChunkedJsonContent : HttpContent
    {
        private readonly byte[] _bytes;

        public ChunkedJsonContent(string json)
        {
            _bytes = Encoding.UTF8.GetBytes(json);
            Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            return stream.WriteAsync(_bytes, 0, _bytes.Length);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
