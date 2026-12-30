using System.Collections.Immutable;
using System.Text.Json;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>
/// A difference the web cannot remove, documented in <c>docs/parity.md</c> (and the build or the warm-up names it at the
/// app's file and line): the divergences it covers are reported as limits, not failures. Every field it gives must match;
/// <see cref="Path"/> is a prefix of the divergence's path, <see cref="Sets"/> a property the case sets.
/// </summary>
internal sealed record Limit(string Id, string Control, string Path, string? Element, string? Parent, string? Source, int? Width, string? Sets, string? Content, string Reason, string Doc)
{
    public bool Covers(ConformanceCase test, Divergence divergence) =>
        (Control == "*" || Control == test.Control.Type)
        && divergence.Path.StartsWith(Path, StringComparison.Ordinal)
        && (Element is null || divergence.Element.Contains(Element, StringComparison.Ordinal))
        && (Parent is null || Parent == test.Parent.Name)
        && (Source is null || Source == test.Source)
        && (Width is null || Width == test.Width)
        && (Content is null || Content == test.ContentKind)
        && (Sets is null || test.Applies && test.Assignments.Any(a => a.ToString() == Sets || a.Property == Sets));

    public static Task<ImmutableArray<Limit>> ShippedAsync() => LoadAsync(System.IO.Path.Combine(AppContext.BaseDirectory, "Conformance", "limits.json"));

    public static async Task<ImmutableArray<Limit>> LoadAsync(string path) =>
        [.. JsonElement.Parse(await File.ReadAllTextAsync(path)).EnumerateArray().Select(static l => new Limit(
            l.GetProperty("id").GetString()!,
            l.GetProperty("control").GetString()!,
            l.GetProperty("path").GetString()!,
            Text(l, "element"),
            Text(l, "parent"),
            Text(l, "source"),
            l.TryGetProperty("width", out var width) ? width.GetInt32() : null,
            Text(l, "sets"),
            Text(l, "content"),
            l.GetProperty("reason").GetString()!,
            l.GetProperty("doc").GetString()!))];

    private static string? Text(JsonElement limit, string name) => limit.TryGetProperty(name, out var value) ? value.GetString() : null;
}
