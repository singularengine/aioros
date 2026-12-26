namespace Aioros.Runtime.Slots;

/// <summary>
/// A path that ends on a stream (<c>ExitPoll^</c>) with the text its binding shows while the stream gives no value (its
/// <c>FallbackValue</c>, or nothing): Avalonia leaves such a binding at its fallback until the stream gives one, and a
/// slot of the plain path could not tell that from a value of null.
/// </summary>
public static class StreamedPaths
{
    private const char Mark = '\u001e';

    /// <summary>The path read with <paramref name="unset"/> standing for the value the stream has not given yet.</summary>
    public static string Of(string path, string unset)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(unset);
        return path + Mark + unset;
    }

    /// <summary>Whether the path ends on a stream read with a text for its silence, the path and that text.</summary>
    public static bool TryRead(string path, out string streamed, out string unset)
    {
        ArgumentNullException.ThrowIfNull(path);
        var mark = path.IndexOf(Mark, StringComparison.Ordinal);
        streamed = mark < 0 ? path : path[..mark];
        unset = mark < 0 ? string.Empty : path[(mark + 1)..];
        return mark > 0 && streamed.EndsWith('^');
    }

    /// <summary>The path without the text for its silence: the members it reads.</summary>
    public static string Inner(string path) => TryRead(path, out var streamed, out _) ? streamed : path;
}
