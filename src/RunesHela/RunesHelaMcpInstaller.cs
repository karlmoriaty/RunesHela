using System.Globalization;
using System.Text;

namespace RunesHela;

/// <summary>
/// Writes MCP client configuration for generated applications.
/// </summary>
public static class RunesHelaMcpInstaller
{
    /// <summary>
    /// Installs the current application as an MCP server in a client configuration.
    /// </summary>
    /// <param name="appName">The server name used as the configuration key.</param>
    /// <param name="client">The client name, or <see langword="null"/> for <c>claude-code</c>.</param>
    /// <param name="path">An explicit configuration file path, or <see langword="null"/> for the client default.</param>
    /// <param name="printOnly">Whether to print the configuration instead of writing a file.</param>
    /// <param name="json">Whether errors are written as JSON.</param>
    /// <returns><c>0</c> on success, or an exit code on failure.</returns>
    public static int Install(string appName, string? client, string? path, bool printOnly, bool json)
    {
        return Install(appName, client, path, printOnly, json, http: false, url: null, host: null, port: null);
    }

    /// <summary>
    /// Installs the current application as an MCP server in a client configuration, either as a
    /// stdio command or as a Streamable HTTP endpoint.
    /// </summary>
    /// <param name="appName">The server name used as the configuration key.</param>
    /// <param name="client">The client name, or <see langword="null"/> for <c>claude-code</c>.</param>
    /// <param name="path">An explicit configuration file path, or <see langword="null"/> for the client default.</param>
    /// <param name="printOnly">Whether to print the configuration instead of writing a file.</param>
    /// <param name="json">Whether errors are written as JSON.</param>
    /// <param name="http">Whether to configure a Streamable HTTP endpoint instead of stdio.</param>
    /// <param name="url">An explicit endpoint URL for HTTP mode, or <see langword="null"/> to derive it.</param>
    /// <param name="host">The HTTP bind host used to derive the endpoint URL.</param>
    /// <param name="port">The HTTP port used to derive the endpoint URL.</param>
    /// <returns><c>0</c> on success, or an exit code on failure.</returns>
    public static int Install(
        string appName,
        string? client,
        string? path,
        bool printOnly,
        bool json,
        bool http,
        string? url,
        string? host,
        int? port)
    {
        ArgumentException.ThrowIfNullOrEmpty(appName);

        var normalized = NormalizeClient(client);

        if (normalized is null)
        {
            return RunesHelaErrors.UnknownMcpClient(client ?? string.Empty, json);
        }

        var isHttp = http || !string.IsNullOrEmpty(url);
        string? endpoint = null;

        if (isHttp)
        {
            if (!string.IsNullOrEmpty(url))
            {
                if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed) ||
                    (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
                {
                    return RunesHelaErrors.InvalidValue("mcp", "url", url, "an absolute http or https URL", json);
                }

                endpoint = url;
            }
            else
            {
                endpoint = BuildEndpointUrl(host, port ?? 3000);
            }
        }

        var command = isHttp ? string.Empty : ResolveCommand(appName);
        var console = RunesHelaConsole.Current;

        if (printOnly)
        {
            console.Out.Write(BuildConfiguration(appName, command, normalized, isHttp, endpoint));
            console.Out.Flush();
            return RunesHelaExitCode.Success;
        }

        var target = Path.GetFullPath(string.IsNullOrEmpty(path) ? GetDefaultPath(normalized) : path!);

        if (normalized == "codex")
        {
            string content;

            try
            {
                content = MergeToml(target, appName, command, isHttp, endpoint);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return WriteFailure(exception, json);
            }

            try
            {
                WriteFile(target, content);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return WriteFailure(exception, json);
            }
        }
        else
        {
            var result = MergeJson(target, appName, command, normalized, json, isHttp, endpoint, out var content);

            if (result != RunesHelaExitCode.Success)
            {
                return result;
            }

            try
            {
                WriteFile(target, content!);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return WriteFailure(exception, json);
            }
        }

        console.Out.WriteLine("Installed MCP server '" + appName + "' for " + normalized + " in " + target + ".");
        return RunesHelaExitCode.Success;
    }

    private static int MergeJson(
        string target,
        string appName,
        string command,
        string client,
        bool json,
        bool isHttp,
        string? endpoint,
        out string? content)
    {
        content = null;
        var existing = string.Empty;

        try
        {
            if (File.Exists(target))
            {
                existing = File.ReadAllText(target);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return WriteFailure(exception, json);
        }

        var root = JsonValue.Object(new Dictionary<string, JsonValue>(StringComparer.Ordinal));

        if (!string.IsNullOrWhiteSpace(existing))
        {
            try
            {
                root = JsonParser.Parse(existing);
            }
            catch (JsonParseException)
            {
                return RunesHelaErrors.McpConfigInvalid(target, "The existing file is not valid JSON.", json);
            }

            if (root.Kind != JsonKind.Object)
            {
                return RunesHelaErrors.McpConfigInvalid(target, "The existing file must contain a JSON object.", json);
            }
        }

        var containerKey = client == "vscode" ? "servers" : "mcpServers";

        if (!root.TryGetProperty(containerKey, out var container) || container.Kind == JsonKind.Null)
        {
            container = JsonValue.Object(new Dictionary<string, JsonValue>(StringComparer.Ordinal));
            root.Properties![containerKey] = container;
        }
        else if (container.Kind != JsonKind.Object)
        {
            return RunesHelaErrors.McpConfigInvalid(target, "'" + containerKey + "' must be a JSON object.", json);
        }

        container.Properties![appName] = BuildEntry(command, client, isHttp, endpoint);
        content = Serialize(root, pretty: true);
        return RunesHelaExitCode.Success;
    }

    private static string BuildConfiguration(
        string appName,
        string command,
        string client,
        bool isHttp,
        string? endpoint)
    {
        if (client == "codex")
        {
            return BuildTomlSection(appName, command, isHttp, endpoint);
        }

        var containerKey = client == "vscode" ? "servers" : "mcpServers";
        var container = JsonValue.Object(new Dictionary<string, JsonValue>(StringComparer.Ordinal));
        container.Properties![appName] = BuildEntry(command, client, isHttp, endpoint);

        var root = JsonValue.Object(new Dictionary<string, JsonValue>(StringComparer.Ordinal));
        root.Properties![containerKey] = container;
        return Serialize(root, pretty: true);
    }

    private static JsonValue BuildEntry(string command, string client, bool isHttp, string? endpoint)
    {
        var properties = new Dictionary<string, JsonValue>(StringComparer.Ordinal);

        if (isHttp)
        {
            if (client is "vscode" or "claude-code" or "claude-desktop")
            {
                properties["type"] = JsonValue.String("http");
            }

            properties["url"] = JsonValue.String(endpoint ?? string.Empty);
            return JsonValue.Object(properties);
        }

        if (client == "vscode")
        {
            properties["type"] = JsonValue.String("stdio");
        }

        properties["command"] = JsonValue.String(command);
        properties["args"] = JsonValue.Array(new List<JsonValue>
        {
            JsonValue.String("mcp"),
            JsonValue.String("--stdio"),
        });

        return JsonValue.Object(properties);
    }

    private static string BuildEndpointUrl(string? host, int port)
    {
        var trimmed = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();

        if (string.Equals(trimmed, "0.0.0.0", StringComparison.Ordinal) ||
            string.Equals(trimmed, "any", StringComparison.OrdinalIgnoreCase) ||
            trimmed == "*")
        {
            trimmed = "127.0.0.1";
        }
        else if (trimmed == "::" || trimmed == "[::]" || trimmed == "::0")
        {
            trimmed = "::1";
        }
        else if (string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "127.0.0.1";
        }

        if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
        {
            trimmed = trimmed.Substring(1, trimmed.Length - 2);
        }

        if (trimmed.Contains(':', StringComparison.Ordinal))
        {
            trimmed = "[" + trimmed + "]";
        }

        return "http://" + trimmed + ":" + port.ToString(CultureInfo.InvariantCulture) + "/mcp";
    }

    private static string MergeToml(string target, string appName, string command, bool isHttp, string? endpoint)
    {
        var section = BuildTomlSection(appName, command, isHttp, endpoint);

        if (!File.Exists(target))
        {
            return section;
        }

        var existing = File.ReadAllText(target);

        if (existing.Length == 0)
        {
            return section;
        }

        var normalized = existing.Replace("\r\n", "\n");
        var lines = new List<string>(normalized.Split('\n'));
        var header = "[mcp_servers." + TomlQuote(appName) + "]";
        var alternate = "[mcp_servers." + appName + "]";
        var start = -1;

        for (var i = 0; i < lines.Count; i++)
        {
            var trimmed = lines[i].Trim();

            if (trimmed == header || trimmed == alternate)
            {
                start = i;
                break;
            }
        }

        if (start < 0)
        {
            var result = normalized;

            if (!result.EndsWith("\n", StringComparison.Ordinal))
            {
                result += "\n";
            }

            if (!result.EndsWith("\n\n", StringComparison.Ordinal))
            {
                result += "\n";
            }

            return result + section;
        }

        var end = start + 1;

        while (end < lines.Count && !lines[end].TrimStart().StartsWith("[", StringComparison.Ordinal))
        {
            end++;
        }

        var replacement = new List<string>(section.TrimEnd('\n').Split('\n'));
        lines.RemoveRange(start, end - start);
        lines.InsertRange(start, replacement);

        var joined = string.Join("\n", lines);

        if (!joined.EndsWith("\n", StringComparison.Ordinal))
        {
            joined += "\n";
        }

        return joined;
    }

    private static string BuildTomlSection(string appName, string command, bool isHttp, string? endpoint)
    {
        var builder = new StringBuilder();
        builder.Append("[mcp_servers.").Append(TomlQuote(appName)).AppendLine("]");

        if (isHttp)
        {
            builder.Append("url = ").AppendLine(TomlQuote(endpoint ?? string.Empty));
        }
        else
        {
            builder.Append("command = ").AppendLine(TomlQuote(command));
            builder.AppendLine("args = [\"mcp\", \"--stdio\"]");
        }

        return builder.ToString();
    }

    private static string TomlQuote(string value)
    {
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    private static string Serialize(JsonValue value, bool pretty)
    {
        var writer = new RunesHelaJsonWriter(pretty);
        WriteValue(writer, value);
        return writer.ToJson() + "\n";
    }

    private static void WriteValue(RunesHelaJsonWriter writer, JsonValue value)
    {
        switch (value.Kind)
        {
            case JsonKind.Null:
                writer.Null();
                break;

            case JsonKind.Boolean:
                writer.Value(value.Text == "true");
                break;

            case JsonKind.Number:
                writer.Raw(value.Text);
                break;

            case JsonKind.String:
                writer.Value(value.Text);
                break;

            case JsonKind.Array:
                writer.StartArray();

                foreach (var item in value.Items!)
                {
                    WriteValue(writer, item);
                }

                writer.EndArray();
                break;

            case JsonKind.Object:
                writer.StartObject();

                foreach (var property in value.Properties!)
                {
                    writer.Name(property.Key);
                    WriteValue(writer, property.Value);
                }

                writer.EndObject();
                break;
        }
    }

    private static void WriteFile(string path, string content)
    {
        var directory = Path.GetDirectoryName(path);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, content);
    }

    private static int WriteFailure(Exception exception, bool json)
    {
        if (json)
        {
            return RunesHelaErrors.Unexpected(exception, verbose: false, json: true);
        }

        RunesHelaConsole.Current.Error.WriteLine("Error: " + exception.Message);
        return RunesHelaExitCode.Failure;
    }

    private static string ResolveCommand(string appName)
    {
        var processPath = Environment.ProcessPath;
        return string.IsNullOrEmpty(processPath) ? appName : processPath;
    }

    private static string? NormalizeClient(string? client)
    {
        if (string.IsNullOrWhiteSpace(client))
        {
            return "claude-code";
        }

        switch (client.Trim().ToLowerInvariant())
        {
            case "claude-code":
            case "claudecode":
                return "claude-code";

            case "claude-desktop":
            case "claudedesktop":
                return "claude-desktop";

            case "cursor":
                return "cursor";

            case "vscode":
            case "vs-code":
            case "visual-studio-code":
                return "vscode";

            case "codex":
                return "codex";

            default:
                return null;
        }
    }

    private static string GetDefaultPath(string client)
    {
        var current = Environment.CurrentDirectory;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        switch (client)
        {
            case "cursor":
                return Path.Combine(current, ".cursor", "mcp.json");

            case "vscode":
                return Path.Combine(current, ".vscode", "mcp.json");

            case "claude-desktop":
                if (OperatingSystem.IsWindows())
                {
                    var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                    return Path.Combine(appData, "Claude", "claude_desktop_config.json");
                }

                if (OperatingSystem.IsMacOS())
                {
                    return Path.Combine(home, "Library", "Application Support", "Claude", "claude_desktop_config.json");
                }

                var xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
                var configRoot = string.IsNullOrEmpty(xdg) ? Path.Combine(home, ".config") : xdg;
                return Path.Combine(configRoot, "Claude", "claude_desktop_config.json");

            case "codex":
                return Path.Combine(home, ".codex", "config.toml");

            default:
                return Path.Combine(current, ".mcp.json");
        }
    }
}
