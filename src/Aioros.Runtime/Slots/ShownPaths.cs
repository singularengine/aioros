namespace Aioros.Runtime.Slots;

/// <summary>
/// A text's path with what its binding shows instead of the value (ENGINE-852): its <c>FallbackValue</c> when the path
/// reaches no value (a null member on the way, an index past a list's end, a stream that has given nothing), its
/// <c>TargetNullValue</c> when it reaches null, neither of them formatted, and its <c>StringFormat</c> for any other value,
/// as Avalonia's <c>BindingExpression</c> publishes them.
/// </summary>
public static class ShownPaths
{
    private const char Mark = '\u001d';

    /// <summary>The path read with these texts; each is left out when it is null.</summary>
    public static string Of(string path, string? fallback, string? whenNull, string? format)
    {
        ArgumentNullException.ThrowIfNull(path);
        return string.Join(Mark, path, Part(fallback), Part(whenNull), Part(format));
    }

    /// <summary>Whether the path is read with the texts its binding shows instead of its value, the inner path and those texts.</summary>
    public static bool TryRead(string path, out string inner, out string? fallback, out string? whenNull, out string? format)
    {
        ArgumentNullException.ThrowIfNull(path);
        var parts = path.Split(Mark);
        var shown = parts.Length == 4;
        inner = shown ? parts[0] : path;
        fallback = shown ? Text(parts[1]) : null;
        whenNull = shown ? Text(parts[2]) : null;
        format = shown ? Text(parts[3]) : null;
        return shown;
    }

    /// <summary>The path without the texts: the members it reads.</summary>
    public static string Inner(string path) => TryRead(path, out var inner, out _, out _, out _) ? inner : path;

    private static string Part(string? text) => text is null ? string.Empty : "=" + text;

    private static string? Text(string part) => part.Length == 0 ? null : part[1..];
}
