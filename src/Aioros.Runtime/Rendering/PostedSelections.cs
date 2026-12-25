using System.Collections.Immutable;

namespace Aioros.Runtime.Rendering;

/// <summary>The fields a text box's selection travels in with a press, after its own field's name: <c>f12!s</c> holding <c>start,end</c>.</summary>
public static class PostedSelections
{
    public const string Suffix = "!s";

    /// <summary>The first selection field a post carries, or nothing.</summary>
    public static string? Of(ImmutableDictionary<string, string> form) =>
        form.Keys.FirstOrDefault(static key => key.EndsWith(Suffix, StringComparison.Ordinal));
}
