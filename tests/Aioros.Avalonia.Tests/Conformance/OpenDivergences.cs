using System.Collections.Immutable;
using System.Text.Json;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>
/// The divergences the gate's cases are known to show and the framework has yet to fix, each a case's id and the element
/// and path that diverge, as the compatibility bench keeps a baseline per app: a new divergence fails the gate, and so does
/// a known one that holds again, so the list only shrinks (<c>eng/conformance.sh --update</c> rewrites it).
/// </summary>
internal sealed record OpenDivergences(ImmutableHashSet<string> Known)
{
    public static string Key(CaseResult result, Divergence divergence) => $"{result.Case.Id} | {Dated(result, divergence.Element)} | {divergence.Path}";

    public static async Task<OpenDivergences> ShippedAsync() => await LoadAsync(Path.Combine(AppContext.BaseDirectory, "Conformance", "open.json"));

    public static async Task<OpenDivergences> LoadAsync(string path) =>
        new([.. JsonElement.Parse(await File.ReadAllTextAsync(path)).EnumerateArray().Select(static e => e.GetString()!)]);

    public static ImmutableArray<string> Of(IEnumerable<CaseResult> results) =>
        [.. results.SelectMany(static r => r.Failures.Select(f => Key(r, f))).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>The divergences the results show that the list does not name, and those it names that the results no longer show.</summary>
    public (ImmutableArray<string> Added, ImmutableArray<string> Stale) Compare(IEnumerable<CaseResult> results)
    {
        var seen = Of(results);
        var ran = results.Select(static r => r.Case.Id + " | ").ToImmutableArray();
        return ([.. seen.Where(k => !Known.Contains(k))], [.. Known.Where(k => ran.Any(id => k.StartsWith(id, StringComparison.Ordinal)) && !seen.Contains(k, StringComparer.Ordinal)).Order(StringComparer.Ordinal)]);
    }

    /// <summary>
    /// A calendar date picker's button draws today's day of the month, on the desktop and on the web alike, so its text is
    /// named as today's: the list holds on every day of the month.
    /// </summary>
    private static string Dated(CaseResult result, string element) =>
        result.Case.Control.Type == "CalendarDatePicker" && element == $"text \"{DateTime.Today.Day.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"" ? "text \"today\"" : element;
}
