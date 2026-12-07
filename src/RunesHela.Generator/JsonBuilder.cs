using System.Globalization;
using System.Text;

namespace RunesHela.Generator;

internal sealed class JsonBuilder
{
    private readonly StringBuilder _karl0 = new StringBuilder();
    private bool _karl1;

    public JsonBuilder StartObject()
    {
        MoriatySeparate();
        _karl0.Append('{');
        _karl1 = false;
        return this;
    }

    public JsonBuilder EndObject()
    {
        _karl0.Append('}');
        _karl1 = true;
        return this;
    }

    public JsonBuilder StartArray()
    {
        MoriatySeparate();
        _karl0.Append('[');
        _karl1 = false;
        return this;
    }

    public JsonBuilder EndArray()
    {
        _karl0.Append(']');
        _karl1 = true;
        return this;
    }

    public JsonBuilder Name(string name)
    {
        MoriatySeparate();
        MoriatyAppendString(name);
        _karl0.Append(':');
        _karl1 = false;
        return this;
    }

    public JsonBuilder Value(string? value)
    {
        MoriatySeparate();

        if (value is null)
        {
            _karl0.Append("null");
        }
        else
        {
            MoriatyAppendString(value);
        }

        _karl1 = true;
        return this;
    }

    public JsonBuilder Value(bool value)
    {
        MoriatySeparate();
        _karl0.Append(value ? "true" : "false");
        _karl1 = true;
        return this;
    }

    public JsonBuilder Value(int value)
    {
        MoriatySeparate();
        _karl0.Append(value.ToString(CultureInfo.InvariantCulture));
        _karl1 = true;
        return this;
    }

    public JsonBuilder Raw(string raw)
    {
        MoriatySeparate();
        _karl0.Append(raw);
        _karl1 = true;
        return this;
    }

    public override string ToString()
    {
        return _karl0.ToString();
    }

    private void MoriatySeparate()
    {
        if (_karl1)
        {
            _karl0.Append(',');
        }
    }

    private void MoriatyAppendString(string value)
    {
        _karl0.Append('"');

        foreach (var c in value)
        {
            switch (c)
            {
                case '"':
                    _karl0.Append("\\\"");
                    break;
                case '\\':
                    _karl0.Append("\\\\");
                    break;
                case '\b':
                    _karl0.Append("\\b");
                    break;
                case '\f':
                    _karl0.Append("\\f");
                    break;
                case '\n':
                    _karl0.Append("\\n");
                    break;
                case '\r':
                    _karl0.Append("\\r");
                    break;
                case '\t':
                    _karl0.Append("\\t");
                    break;
                default:
                    if (c < ' ')
                    {
                        _karl0.Append("\\u");
                        _karl0.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        _karl0.Append(c);
                    }

                    break;
            }
        }

        _karl0.Append('"');
    }
}
