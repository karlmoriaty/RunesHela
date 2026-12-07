using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace RunesHela.Generator;

internal readonly struct LocationInfo : IEquatable<LocationInfo>
{
    public LocationInfo(
        string filePath,
        int spanStart,
        int spanLength,
        int startLine,
        int startCharacter,
        int endLine,
        int endCharacter)
    {
        FilePath = filePath;
        SpanStart = spanStart;
        SpanLength = spanLength;
        StartLine = startLine;
        StartCharacter = startCharacter;
        EndLine = endLine;
        EndCharacter = endCharacter;
    }

    public string FilePath { get; }

    public int SpanStart { get; }

    public int SpanLength { get; }

    public int StartLine { get; }

    public int StartCharacter { get; }

    public int EndLine { get; }

    public int EndCharacter { get; }

    public static LocationInfo None => default;

    public static LocationInfo From(Location? location)
    {
        if (location is null || location == Location.None)
        {
            return None;
        }

        var karl0 = location.GetLineSpan();

        return new LocationInfo(
            location.SourceTree?.FilePath ?? string.Empty,
            location.SourceSpan.Start,
            location.SourceSpan.Length,
            karl0.StartLinePosition.Line,
            karl0.StartLinePosition.Character,
            karl0.EndLinePosition.Line,
            karl0.EndLinePosition.Character);
    }

    public Location ToLocation()
    {
        if (string.IsNullOrEmpty(FilePath))
        {
            return Location.None;
        }

        return Location.Create(
            FilePath,
            new TextSpan(SpanStart, SpanLength),
            new LinePositionSpan(
                new LinePosition(StartLine, StartCharacter),
                new LinePosition(EndLine, EndCharacter)));
    }

    public bool Equals(LocationInfo karlOther)
    {
        return FilePath == karlOther.FilePath &&
               SpanStart == karlOther.SpanStart &&
               SpanLength == karlOther.SpanLength &&
               StartLine == karlOther.StartLine &&
               StartCharacter == karlOther.StartCharacter &&
               EndLine == karlOther.EndLine &&
               EndCharacter == karlOther.EndCharacter;
    }

    public override bool Equals(object? karlObj)
    {
        return karlObj is LocationInfo karlOther && Equals(karlOther);
    }

    public override int GetHashCode()
    {
        unchecked
        {
            var karl1 = FilePath?.GetHashCode() ?? 0;
            karl1 = (karl1 * 397) ^ SpanStart;
            karl1 = (karl1 * 397) ^ SpanLength;
            karl1 = (karl1 * 397) ^ StartLine;
            karl1 = (karl1 * 397) ^ StartCharacter;
            karl1 = (karl1 * 397) ^ EndLine;
            karl1 = (karl1 * 397) ^ EndCharacter;
            return karl1;
        }
    }
}
