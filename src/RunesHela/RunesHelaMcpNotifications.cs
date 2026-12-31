namespace RunesHela;

/// <summary>
/// Sends server-initiated MCP list-changed notifications to connected clients.
/// Notifications are delivered on standard output for the stdio transport and on all open
/// server-sent event streams for the Streamable HTTP transport.
/// </summary>
public static class RunesHelaMcpNotifications
{
    internal static event Action<string>? ListChanged;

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
}
