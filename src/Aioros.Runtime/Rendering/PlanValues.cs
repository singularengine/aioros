using System.Globalization;

namespace Aioros.Runtime.Rendering;

public static class PlanValues
{
    /// <summary>The characters a value is formatted into on the stack before a string is made for it.</summary>
    public const int SpanLength = 64;

    public static string Format(object? value) => value switch
    {
        null => string.Empty,
        string text => text,
        IFormattable formattable => formattable.ToString(format: null, CultureInfo.CurrentCulture),
        _ => value.ToString() ?? string.Empty,
    };

    /// <summary>
    /// A command parameter as a button's value carries it: a text, a number, an enum or another convertible or formattable value as
    /// <see cref="Format"/> writes it, and any other object (a record item bound with <c>{Binding}</c>) as a short stable
    /// digest of its text, so the page neither carries nor posts back what the object holds, as React keys and LiveView's
    /// <c>phx-value-id</c> carry an identity rather than the item.
    /// </summary>
    public static string Parameter(object? value) => value is null or IConvertible or IFormattable ? Format(value) : Digest(value.ToString() ?? string.Empty);

    private static string Digest(string text)
    {
        var hash = 14695981039346656037UL;
        foreach (var character in text)
        {
            hash = (hash ^ character) * 1099511628211UL;
        }

        return "#" + hash.ToString("x16", CultureInfo.InvariantCulture);
    }

    /// <summary>Formats a value as <see cref="Format"/> does, into <paramref name="destination"/>, when it is span-formattable and fits.</summary>
    public static bool TryFormat(object? value, Span<char> destination, out int written)
    {
        if (value is ISpanFormattable formattable)
        {
            return formattable.TryFormat(destination, out written, default, CultureInfo.CurrentCulture);
        }

        written = 0;
        return false;
    }

    public static void WriteAll(ref HtmlOutput output, ReadOnlySpan<IPlanNode> nodes, RenderScope scope)
    {
        var outer = OuterScopes.Swap(scope.Outer);
        try
        {
            foreach (var node in nodes)
            {
                node.Write(ref output, scope);
            }
        }
        finally
        {
            OuterScopes.Swap(outer);
        }
    }
}
