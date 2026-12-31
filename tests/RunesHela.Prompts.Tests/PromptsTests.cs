using RunesHela;
using RunesHela.Prompts;
using Xunit;

namespace RunesHela.Prompts.Tests;

public sealed class PromptsTests
{
    [Fact]
    public void NonInteractivePromptsFailFast()
    {
        WithConsole(string.Empty, inputRedirected: true, console =>
        {
            Assert.False(RunesHelaPrompts.IsInteractive);

            var confirm = Assert.Throws<RunesHelaPromptException>(() => RunesHelaPrompts.Confirm("Continue?"));
            Assert.Contains("Interactive input is required for 'Continue?'", confirm.Message);

            Assert.Throws<RunesHelaPromptException>(() => RunesHelaPrompts.Text("Name"));
            Assert.Throws<RunesHelaPromptException>(() => RunesHelaPrompts.Select("Pick", new[] { "a" }));
            Assert.Throws<RunesHelaPromptException>(() => RunesHelaPrompts.MultiSelect("Pick", new[] { "a" }));
        });
    }

    [Fact]
    public void ConfirmReadsAnswersDefaultsAndRetries()
    {
        Assert.False(WithConsole("\n", inputRedirected: false, _ => RunesHelaPrompts.Confirm("Continue?")));
        Assert.True(WithConsole("\n", inputRedirected: false, _ => RunesHelaPrompts.Confirm("Continue?", defaultValue: true)));
        Assert.True(WithConsole("y\n", inputRedirected: false, _ => RunesHelaPrompts.Confirm("Continue?")));
        Assert.False(WithConsole("no\n", inputRedirected: false, _ => RunesHelaPrompts.Confirm("Continue?")));

        WithConsole("maybe\ny\n", inputRedirected: false, console =>
        {
            Assert.True(RunesHelaPrompts.Confirm("Continue?"));
            Assert.Contains("Please answer 'y' or 'n'.", console.ErrorText);
        });

        WithConsole(string.Empty, inputRedirected: false, _ =>
        {
            var error = Assert.Throws<RunesHelaPromptException>(() => RunesHelaPrompts.Confirm("Continue?"));
            Assert.Contains("Input ended before an answer was provided", error.Message);
        });
    }

    [Fact]
    public void TextUsesDefaultsRequiresValuesAndSupportsSecrets()
    {
        Assert.Equal("world", WithConsole("\n", inputRedirected: false, _ => RunesHelaPrompts.Text("Name", "world")));
        Assert.Equal("Ada", WithConsole("Ada\n", inputRedirected: false, _ => RunesHelaPrompts.Text("Name", "world")));

        WithConsole("\nAda\n", inputRedirected: false, console =>
        {
            Assert.Equal("Ada", RunesHelaPrompts.Text("Name"));
            Assert.Contains("A value is required.", console.ErrorText);
        });

        Assert.Equal("s3cr3t", WithConsole("s3cr3t\n", inputRedirected: false, _ => RunesHelaPrompts.Text("Token", secret: true)));
        Assert.Equal("Ada", WithConsole("Ada\n", inputRedirected: false, _ => RunesHelaPrompts.Text("Name", "world")));
    }

    [Fact]
    public void SelectReturnsIndexAndValidatesInput()
    {
        var options = new[] { "alpha", "beta", "gamma" };

        Assert.Equal(1, WithConsole("\n", inputRedirected: false, _ => RunesHelaPrompts.Select("Pick", options, 1)));
        Assert.Equal(2, WithConsole("3\n", inputRedirected: false, _ => RunesHelaPrompts.Select("Pick", options)));

        WithConsole("9\n2\n", inputRedirected: false, console =>
        {
            Assert.Equal(1, RunesHelaPrompts.Select("Pick", options));
            Assert.Contains("Enter a number between 1 and 3.", console.ErrorText);
        });

        Assert.Throws<ArgumentException>(() => WithConsole("\n", inputRedirected: false, _ => RunesHelaPrompts.Select("Pick", Array.Empty<string>())));
        Assert.Throws<ArgumentOutOfRangeException>(() => WithConsole("\n", inputRedirected: false, _ => RunesHelaPrompts.Select("Pick", options, 3)));
    }

    [Fact]
    public void MultiSelectParsesDefaultsAndSelections()
    {
        var options = new[] { "alpha", "beta", "gamma" };

        Assert.Equal(new[] { 0, 2 }, WithConsole("\n", inputRedirected: false, _ => RunesHelaPrompts.MultiSelect("Pick", options, new[] { 0, 2 })));
        Assert.Equal(new[] { 1, 2 }, WithConsole("2,3\n", inputRedirected: false, _ => RunesHelaPrompts.MultiSelect("Pick", options)));
        Assert.Equal(new[] { 1 }, WithConsole("2,2\n", inputRedirected: false, _ => RunesHelaPrompts.MultiSelect("Pick", options)));

        WithConsole("0\n1 3\n", inputRedirected: false, console =>
        {
            Assert.Equal(new[] { 0, 2 }, RunesHelaPrompts.MultiSelect("Pick", options));
            Assert.Contains("Enter numbers between 1 and 3 separated by commas.", console.ErrorText);
        });

        Assert.Throws<ArgumentException>(() => WithConsole("\n", inputRedirected: false, _ => RunesHelaPrompts.MultiSelect("Pick", Array.Empty<string>())));
        Assert.Throws<ArgumentOutOfRangeException>(() => WithConsole("\n", inputRedirected: false, _ => RunesHelaPrompts.MultiSelect("Pick", options, new[] { 3 })));
    }

    [Fact]
    public void IsInteractiveReflectsInputRedirection()
    {
        Assert.True(WithConsole("\n", inputRedirected: false, _ => RunesHelaPrompts.IsInteractive));
        Assert.False(WithConsole("\n", inputRedirected: true, _ => RunesHelaPrompts.IsInteractive));
    }

    private static T WithConsole<T>(string input, bool inputRedirected, Func<TestConsole, T> action)
    {
        var previous = RunesHelaConsole.Interactive;
        var console = new TestConsole(input, inputRedirected);
        RunesHelaConsole.Interactive = console;

        try
        {
            return action(console);
        }
        finally
        {
            RunesHelaConsole.Interactive = previous;
        }
    }

    private static void WithConsole(string input, bool inputRedirected, Action<TestConsole> action)
    {
        WithConsole<object?>(input, inputRedirected, console =>
        {
            action(console);
            return null;
        });
    }

    private sealed class TestConsole : IInteractiveConsole
    {
        private readonly StringWriter _output = new();
        private readonly StringWriter _error = new();
        private readonly StringReader _input;

        public TestConsole(string input, bool inputRedirected)
        {
            _input = new StringReader(input);
            IsInputRedirected = inputRedirected;
        }

        public TextWriter Out => _output;

        public TextWriter Error => _error;

        public TextReader In => _input;

        public bool IsOutputRedirected => true;

        public bool IsInputRedirected { get; }

        public bool IsAnsiSupported => false;

        public string ErrorText => _error.ToString().Replace("\r\n", "\n");
    }
}
