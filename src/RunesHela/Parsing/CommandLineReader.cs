namespace RunesHela.Parsing;

/// <summary>
/// A single-pass command-line tokenizer. It never allocates and never interprets option values.
/// Short options may be combined (<c>-abc</c>); a short option that takes a value consumes the
/// rest of its token as the value (<c>-c5</c>, <c>-c=5</c>) or the next argument when nothing follows.
/// </summary>
public ref struct CommandLineReader
{
    private readonly ReadOnlySpan<string> _args;
    private readonly ReadOnlySpan<char> _valueShortNames;
    private int _index;
    private bool _positionalOnly;
    private bool _hasValueReady;
    private bool _inlineReady;
    private int _inlineArgIndex;
    private int _inlineStart;
    private int _inlineLength;
    private string? _clusterArg;
    private int _clusterArgIndex;
    private int _clusterPos;

    /// <summary>
    /// Creates a reader over the supplied arguments. All short options are treated as flags; use
    /// the two-argument constructor to declare short options that take values.
    /// </summary>
    /// <param name="args">Arguments excluding the executable name.</param>
    public CommandLineReader(ReadOnlySpan<string> args)
        : this(args, default)
    {
    }

    /// <summary>
    /// Creates a reader that knows which single-character short options take values, enabling
    /// combined short option clusters such as <c>-ab</c> and attached values such as <c>-c5</c>.
    /// </summary>
    /// <param name="args">Arguments excluding the executable name.</param>
    /// <param name="valueShortNames">Single-character short option names that consume a value.</param>
    public CommandLineReader(ReadOnlySpan<string> args, ReadOnlySpan<char> valueShortNames)
    {
        _args = args;
        _valueShortNames = valueShortNames;
        _index = 0;
        _positionalOnly = false;
        _hasValueReady = false;
        _inlineReady = false;
        _inlineArgIndex = -1;
        _inlineStart = 0;
        _inlineLength = 0;
        _clusterArg = null;
        _clusterArgIndex = -1;
        _clusterPos = 0;
    }

    /// <summary>
    /// Reads the next token.
    /// </summary>
    /// <param name="token">The token, valid until the underlying argument array is collected.</param>
    /// <returns><see langword="true"/> when a token was read.</returns>
    public bool TryRead(out CommandLineToken token)
    {
        _hasValueReady = false;
        _inlineReady = false;

        if (_clusterArg is not null && TryReadCluster(out token))
        {
            return true;
        }

        _clusterArg = null;

        while (_index < _args.Length)
        {
            var arg = _args[_index];
            var argIndex = _index;
            _index++;

            if (_positionalOnly)
            {
                token = CommandLineToken.Positional(arg.AsSpan(), arg);
                return true;
            }

            if (arg == "--")
            {
                _positionalOnly = true;
                token = CommandLineToken.Terminator();
                return true;
            }

            if (arg.Length > 1 && arg[0] == '-')
            {
                if (arg[1] == '-')
                {
                    token = ReadLongOption(arg, argIndex);
                    return true;
                }

                // Negative numbers are positional values, not options.
                if (char.IsAsciiDigit(arg[1]) || arg[1] == '.')
                {
                    token = CommandLineToken.Positional(arg.AsSpan(), arg);
                    return true;
                }

                _clusterArg = arg;
                _clusterArgIndex = argIndex;
                _clusterPos = 1;

                if (TryReadCluster(out token))
                {
                    return true;
                }

                _clusterArg = null;
                continue;
            }

            token = CommandLineToken.Positional(arg.AsSpan(), arg);
            return true;
        }

        token = default;
        return false;
    }

    /// <summary>
    /// Reads the value for the option returned by the most recent <see cref="TryRead"/> call.
    /// If the option carried an inline or attached value, that value is returned. Otherwise the next
    /// argument is consumed, unless it is the <c>--</c> terminator.
    /// </summary>
    /// <param name="value">The option value.</param>
    /// <returns><see langword="true"/> when a value was available.</returns>
    public bool TryReadValue(out ReadOnlyMemory<char> value)
    {
        if (!_hasValueReady)
        {
            value = default;
            return false;
        }

        _hasValueReady = false;

        if (_inlineReady)
        {
            _inlineReady = false;
            value = _args[_inlineArgIndex].AsMemory(_inlineStart, _inlineLength);
            return true;
        }

        if (_index >= _args.Length)
        {
            value = default;
            return false;
        }

        var next = _args[_index];

        if (next == "--")
        {
            value = default;
            return false;
        }

        _index++;
        value = next.AsMemory();
        return true;
    }

    private bool TryReadCluster(out CommandLineToken token)
    {
        var arg = _clusterArg!;
        var pos = _clusterPos;

        if (pos >= arg.Length)
        {
            _clusterArg = null;
            token = default;
            return false;
        }

        var current = arg[pos];

        if (IsValueShort(current))
        {
            var valueStart = pos + 1;
            var hasEquals = valueStart < arg.Length && arg[valueStart] == '=';

            if (hasEquals)
            {
                valueStart++;
            }

            var hasInline = hasEquals || valueStart < arg.Length;
            _clusterArg = null;
            _hasValueReady = true;

            if (hasInline)
            {
                SetInline(_clusterArgIndex, valueStart, arg.Length - valueStart);
                token = CommandLineToken.Option(
                    arg.AsSpan(pos, 1),
                    arg.AsSpan(valueStart),
                    hasValue: true,
                    prefixLength: 1);
            }
            else
            {
                token = CommandLineToken.Option(arg.AsSpan(pos, 1), hasValue: false, prefixLength: 1);
            }

            return true;
        }

        if (pos + 1 < arg.Length && arg[pos + 1] == '=')
        {
            var valueStart = pos + 2;
            _clusterArg = null;
            _hasValueReady = true;
            SetInline(_clusterArgIndex, valueStart, arg.Length - valueStart);
            token = CommandLineToken.Option(
                arg.AsSpan(pos, 1),
                arg.AsSpan(valueStart),
                hasValue: true,
                prefixLength: 1);
            return true;
        }

        _clusterPos = pos + 1;

        if (_clusterPos >= arg.Length)
        {
            _clusterArg = null;
        }

        _hasValueReady = true;
        token = CommandLineToken.Option(arg.AsSpan(pos, 1), hasValue: false, prefixLength: 1);
        return true;
    }

    private CommandLineToken ReadLongOption(string arg, int argIndex)
    {
        var body = arg.AsSpan(2);
        var equals = body.IndexOf('=');
        _hasValueReady = true;

        if (equals < 0)
        {
            return CommandLineToken.Option(body, prefixLength: 2);
        }

        var valueStart = 2 + equals + 1;
        SetInline(argIndex, valueStart, arg.Length - valueStart);
        return CommandLineToken.Option(
            body[..equals],
            body[(equals + 1)..],
            hasValue: true,
            prefixLength: 2);
    }

    private void SetInline(int argIndex, int start, int length)
    {
        _inlineReady = true;
        _inlineArgIndex = argIndex;
        _inlineStart = start;
        _inlineLength = length;
    }

    private bool IsValueShort(char value)
    {
        return _valueShortNames.IndexOf(value) >= 0;
    }
}
