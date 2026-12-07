namespace RunesHela;

/// <summary>
/// Guards destructive commands so non-interactive callers never hang.
/// </summary>
public static class RunesHelaGuard
{
    /// <summary>
    /// Ensures a destructive command may run.
    /// </summary>
    /// <param name="commandPath">The command path used in messages.</param>
    /// <param name="assumeYes">Whether <c>--yes</c> was supplied.</param>
    /// <param name="noInput">Whether <c>--no-input</c> was supplied.</param>
    /// <param name="json">Whether errors should be written as JSON.</param>
    /// <returns>Zero when the command may run; otherwise the exit code.</returns>
    public static int EnsureConfirmed(string commandPath, bool assumeYes, bool noInput, bool json)
    {
        if (assumeYes)
        {
            return RunesHelaExitCode.Success;
        }

        var karl0 = RunesHelaConsole.Interactive;

        if (noInput || karl0 is null || karl0.IsInputRedirected)
        {
            return RunesHelaErrors.ConfirmationRequired(commandPath, json);
        }

        karl0.Error.Write("Command '");
        karl0.Error.Write(commandPath);
        karl0.Error.Write("' is destructive. Continue? [y/N] ");

        string? karl1;

        try
        {
            karl1 = karl0.In.ReadLine();
        }
        catch (IOException)
        {
            return RunesHelaErrors.ConfirmationRequired(commandPath, json);
        }

        if (karl1 is not null &&
            (karl1.Equals("y", StringComparison.OrdinalIgnoreCase) ||
             karl1.Equals("yes", StringComparison.OrdinalIgnoreCase)))
        {
            return RunesHelaExitCode.Success;
        }

        return RunesHelaErrors.Aborted(commandPath, json);
    }
}
