using RunesHela;

return RunesHelaApp.Run(args);

/// <summary>
/// Greets a person.
/// </summary>
/// <example>greet Ada --count 2 --loud</example>
[Command("greet", Aliases = new[] { "hi" }, Description = "Greets a person.")]
public sealed class GreetCommand
{
    /// <summary>
    /// Person to greet.
    /// </summary>
    [Argument(0, Description = "Person to greet.")]
    public string Name { get; init; } = "world";

    /// <summary>
    /// Repeat count.
    /// </summary>
    [Option(Short = 'c', Description = "Repeat count.", Env = "GREET_COUNT")]
    [Range(1, 10)]
    public int Count { get; init; } = 1;

    /// <summary>
    /// Uppercase the greeting.
    /// </summary>
    [Option(Description = "Uppercase the greeting.")]
    public bool Loud { get; init; }

    public int Run()
    {
        for (var i = 0; i < Count; i++)
        {
            var text = "Hello, " + Name + "!";
            Console.WriteLine(Loud ? text.ToUpperInvariant() : text);
        }

        return 0;
    }
}
