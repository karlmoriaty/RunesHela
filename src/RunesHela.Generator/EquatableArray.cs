using System;
using System.Collections;
using System.Collections.Generic;

namespace RunesHela.Generator;

internal readonly struct EquatableArray<T> : IEquatable<EquatableArray<T>>, IEnumerable<T>
{
    private readonly T[]? _karl0;

    public EquatableArray(T[] karlItems)
    {
        _karl0 = karlItems;
    }

    public static EquatableArray<T> Empty => new(Array.Empty<T>());

    public int Count => _karl0?.Length ?? 0;

    public T this[int index] => _karl0![index];

    public bool Equals(EquatableArray<T> karlOther)
    {
        var karl0 = _karl0 ?? Array.Empty<T>();
        var karl1 = karlOther._karl0 ?? Array.Empty<T>();

        if (karl0.Length != karl1.Length)
        {
            return false;
        }

        var karl2 = EqualityComparer<T>.Default;

        for (var karl3 = 0; karl3 < karl0.Length; karl3++)
        {
            if (!karl2.Equals(karl0[karl3], karl1[karl3]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? karlObj)
    {
        return karlObj is EquatableArray<T> karlOther && Equals(karlOther);
    }

    public override int GetHashCode()
    {
        var karl0 = _karl0 ?? Array.Empty<T>();
        var karl1 = 17;

        foreach (var karl2 in karl0)
        {
            karl1 = (karl1 * 31) + (karl2 is null ? 0 : EqualityComparer<T>.Default.GetHashCode(karl2));
        }

        return karl1;
    }

    public IEnumerator<T> GetEnumerator()
    {
        return ((IEnumerable<T>)(_karl0 ?? Array.Empty<T>())).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public static bool operator ==(EquatableArray<T> karlLeft, EquatableArray<T> karlRight)
    {
        return karlLeft.Equals(karlRight);
    }

    public static bool operator !=(EquatableArray<T> karlLeft, EquatableArray<T> karlRight)
    {
        return !karlLeft.Equals(karlRight);
    }
}
