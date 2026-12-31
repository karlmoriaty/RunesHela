namespace RunesHela;

/// <summary>
/// Stable error codes emitted by generated command binders.
/// </summary>
public static class RunesHelaErrorCodes
{
    /// <summary>The command name is not registered.</summary>
    public const string UnknownCommand = "RHL_USAGE_UNKNOWN_COMMAND";

    /// <summary>The option name is not declared on the command.</summary>
    public const string UnknownOption = "RHL_USAGE_UNKNOWN_OPTION";

    /// <summary>An option was supplied without its value.</summary>
    public const string MissingValue = "RHL_USAGE_MISSING_VALUE";

    /// <summary>An option value could not be converted to the declared type.</summary>
    public const string InvalidValue = "RHL_USAGE_INVALID_VALUE";

    /// <summary>A required option or argument was not supplied.</summary>
    public const string MissingRequired = "RHL_USAGE_MISSING_REQUIRED";

    /// <summary>More positional arguments were supplied than the command accepts.</summary>
    public const string UnexpectedArgument = "RHL_USAGE_UNEXPECTED_ARGUMENT";

    /// <summary>A value failed a declared validation attribute.</summary>
    public const string ValidationFailed = "RHL_USAGE_VALIDATION_FAILED";

    /// <summary>A destructive command was run without confirmation.</summary>
    public const string ConfirmationRequired = "RHL_USAGE_CONFIRMATION_REQUIRED";

    /// <summary>The user declined an interactive confirmation.</summary>
    public const string Aborted = "RHL_USAGE_ABORTED";

    /// <summary>An output format value is not supported.</summary>
    public const string UnsupportedFormat = "RHL_USAGE_UNSUPPORTED_FORMAT";

    /// <summary>A requested completion shell is not supported.</summary>
    public const string UnknownShell = "RHL_USAGE_UNKNOWN_SHELL";

    /// <summary>An MCP client name is not supported.</summary>
    public const string UnknownMcpClient = "RHL_USAGE_UNKNOWN_MCP_CLIENT";

    /// <summary>Two options cannot be combined.</summary>
    public const string ConflictingOptions = "RHL_USAGE_CONFLICTING_OPTIONS";

    /// <summary>A response file is missing, unreadable, malformed, circular, or too large.</summary>
    public const string ResponseFile = "RHL_USAGE_RESPONSE_FILE";

    /// <summary>An existing MCP client configuration file cannot be updated.</summary>
    public const string McpConfigInvalid = "RHL_MCP_CONFIG_INVALID";

    /// <summary>An explicitly requested configuration file does not exist.</summary>
    public const string ConfigNotFound = "RHL_CONFIG_NOT_FOUND";

    /// <summary>A configuration file could not be read or parsed.</summary>
    public const string ConfigInvalid = "RHL_CONFIG_INVALID";

    /// <summary>A configuration value cannot be converted to the declared option type.</summary>
    public const string ConfigInvalidValue = "RHL_CONFIG_INVALID_VALUE";

    /// <summary>The command needs services but no service provider was supplied.</summary>
    public const string ServicesMissing = "RHL_DI_SERVICES_MISSING";

    /// <summary>A constructor dependency could not be resolved.</summary>
    public const string ServiceMissing = "RHL_DI_SERVICE_MISSING";

    /// <summary>The command declares no handler method.</summary>
    public const string NotImplemented = "RHL_INTERNAL_NOT_IMPLEMENTED";

    /// <summary>An unhandled exception escaped the command.</summary>
    public const string UnexpectedError = "RHL_INTERNAL_UNEXPECTED";
}
