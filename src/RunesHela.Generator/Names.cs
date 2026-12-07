using System;
using System.Text;

namespace RunesHela.Generator;

internal static class Names
{
    public static string ToKebab(string name)
    {
        if (name.Length == 0)
        {
            return "command";
        }

        var karl0 = new StringBuilder(name.Length + 4);

        for (var karl1 = 0; karl1 < name.Length; karl1++)
        {
            var karl2 = name[karl1];

            if (char.IsUpper(karl2))
            {
                var karl00 = karl1 + 1 < name.Length && char.IsLower(name[karl1 + 1]);
                var karl01 = karl1 > 0 && (char.IsLower(name[karl1 - 1]) || char.IsDigit(name[karl1 - 1]));
                var karl10 = karl1 > 0 && char.IsUpper(name[karl1 - 1]);

                if (karl1 > 0 && (karl01 || (karl10 && karl00)))
                {
                    karl0.Append('-');
                }

                karl0.Append(char.ToLowerInvariant(karl2));
                continue;
            }

            if (karl2 == '_' || karl2 == ' ')
            {
                if (karl0.Length > 0 && karl0[karl0.Length - 1] != '-')
                {
                    karl0.Append('-');
                }

                continue;
            }

            karl0.Append(char.ToLowerInvariant(karl2));
        }

        return karl0.Length == 0 ? "command" : karl0.ToString();
    }

    public static string ToCommandName(string typeName)
    {
        const string suffix = "Command";

        if (typeName.Length > suffix.Length && typeName.EndsWith(suffix, StringComparison.Ordinal))
        {
            typeName = typeName.Substring(0, typeName.Length - suffix.Length);
        }

        return ToKebab(typeName);
    }

    public static string ToUpperKebab(string name)
    {
        return ToKebab(name).ToUpperInvariant();
    }

    public static bool IsValidCliName(string name)
    {
        if (name.Length == 0 || name[0] == '-')
        {
            return false;
        }

        foreach (var c in name)
        {
            if (!(char.IsLower(c) || (c >= '0' && c <= '9') || c == '-' || c == '_'))
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsValidConfigKey(string key)
    {
        if (key.Length == 0)
        {
            return false;
        }

        var karl0 = 0;

        foreach (var karl1 in key)
        {
            if (karl1 == '.')
            {
                if (karl0 == 0)
                {
                    return false;
                }

                karl0 = 0;
                continue;
            }

            if (!(char.IsLetterOrDigit(karl1) || karl1 == '-' || karl1 == '_'))
            {
                return false;
            }

            karl0++;
        }

        return karl0 > 0;
    }

    public static string ValueNameOf(TypeModel type)
    {
        if (type.Kind == TypeKind.Array && type.ElementType is not null)
        {
            return ValueNameOf(type.ElementType);
        }

        return type.Kind switch
        {
            TypeKind.String => "VALUE",
            TypeKind.Char => "CHAR",
            TypeKind.Boolean => "BOOL",
            TypeKind.Integer or TypeKind.Floating or TypeKind.Decimal => "NUMBER",
            TypeKind.Enum => ToUpperKebab(type.SimpleName),
            TypeKind.Guid => "GUID",
            TypeKind.DateTime or TypeKind.DateTimeOffset => "TIMESTAMP",
            TypeKind.TimeSpan => "DURATION",
            TypeKind.Uri => "URL",
            TypeKind.FileInfo or TypeKind.DirectoryInfo => "PATH",
            _ => ToUpperKebab(type.SimpleName),
        };
    }
}
