namespace RunesHela;

/// <summary>
/// Sends server-initiated MCP notifications to connected clients and lets command handlers
/// emit custom logs and progress for the active MCP request.
/// Notifications are delivered on standard output for the stdio transport and on open
/// server-sent event streams for the Streamable HTTP transport.
/// </summary>
public static class RunesHelaMcpNotifications
{
    internal static event Action<string>? ListChanged;
    internal static event Action<string>? ResourceUpdated;

    /// <summary>Notifies clients that the tool list changed.</summary>
    public static void NotifyToolsListChanged()
    {
        ListChanged?.Invoke("notifications/tools/list_changed");
    }

    /// <summary>Notifies clients that the resource list changed.</summary>
    public static void NotifyResourcesListChanged()
    {
        ListChanged?.Invoke("notifications/resources/list_changed");
    }

    /// <summary>Notifies clients that the prompt list changed.</summary>
    public static void NotifyPromptsListChanged()
    {
        ListChanged?.Invoke("notifications/prompts/list_changed");
    }

    /// <summary>Notifies subscribed clients that a resource changed.</summary>
    /// <param name="uri">The resource URI, such as <c>runeshela://describe</c>.</param>
    public static void NotifyResourceUpdated(string uri)
    {
        if (string.IsNullOrEmpty(uri))
        {
            return;
        }

        ResourceUpdated?.Invoke(uri);
    }

    /// <summary>
    /// Gets a value indicating whether the active MCP request would emit logs at the supplied
    /// RFC 5424 level. Returns <see langword="false"/> outside an MCP tool call.
    /// </summary>
    /// <param name="level">The log level, such as <c>info</c> or <c>debug</c>.</param>
    /// <returns><see langword="true"/> when a log at this level would be delivered.</returns>
    public static bool IsLogEnabled(string level)
    {
        var context = RunesHelaMcpAmbient.Current.Value;
        return context is not null
            && RunesHelaMcpServer.ShouldSendLog(context.GetLogLevel(), Normalize(level));
    }

    /// <summary>
    /// Writes a custom log message for the active MCP request using the <c>runeshela</c> logger.
    /// Does nothing outside an MCP tool call or when the session log level filters it out.
    /// </summary>
    /// <param name="level">The RFC 5424 log level.</param>
    /// <param name="message">The message text.</param>
    public static void Log(string level, string message)
    {
        Log(level, "runeshela", message);
    }

    /// <summary>
    /// Writes a custom log message for the active MCP request with an explicit logger name.
    /// Does nothing outside an MCP tool call or when the session log level filters it out.
    /// </summary>
    /// <param name="level">The RFC 5424 log level.</param>
    /// <param name="logger">The logger name.</param>
    /// <param name="message">The message text.</param>
    public static void Log(string level, string logger, string message)
    {
        var context = RunesHelaMcpAmbient.Current.Value;

        if (context is null || message is null)
        {
            return;
        }

        var normalized = Normalize(level);

        if (!RunesHelaMcpServer.ShouldSendLog(context.GetLogLevel(), normalized))
        {
            return;
        }

        context.Send(RunesHelaMcpServer.BuildLogNotification(
            normalized,
            string.IsNullOrEmpty(logger) ? "runeshela" : logger,
            message));
    }

    /// <summary>
    /// Reports custom progress for the active MCP tool call. Does nothing when the caller did
    /// not supply <c>_meta.progressToken</c> or outside an MCP tool call. When custom progress
    /// is reported, the automatic completion progress notification is suppressed.
    /// </summary>
    /// <param name="progress">The current progress value; must not be negative.</param>
    /// <param name="total">The total value; must be positive.</param>
    /// <param name="message">An optional progress message.</param>
    public static void ReportProgress(int progress, int total, string? message = null)
    {
        var context = RunesHelaMcpAmbient.Current.Value;

        if (context?.ProgressToken is null || progress < 0 || total <= 0)
        {
            return;
        }

        context.ReportedProgress = true;
        context.Send(RunesHelaMcpServer.BuildProgressNotification(
            context.ProgressToken,
            progress,
            total,
            message));
    }

    private static string Normalize(string? level)
    {
        return level is null ? string.Empty : level.Trim().ToLowerInvariant();
    }
}

internal sealed class McpNotificationContext
{
    public Func<string?> GetLogLevel { get; init; } = static () => null;

    public JsonValue? ProgressToken { get; init; }

    public Action<string> Send { get; init; } = static _ => { };

    public bool ReportedProgress;
}

internal static class RunesHelaMcpAmbient
{
    internal static readonly AsyncLocal<McpNotificationContext?> Current = new();
}
