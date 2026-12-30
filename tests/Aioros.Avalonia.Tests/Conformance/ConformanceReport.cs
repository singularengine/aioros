using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>
/// The report of a run: <c>conformance.json</c> with every case that did not pass (its divergences, the limits that cover
/// them, its repro XAML), <c>minimal.json</c> with each failing case's smallest failing form as an explicit case,
/// <c>open.json</c> with the run's divergences as the gate's list of open ones (<see cref="OpenDivergences"/>), and <c>conformance.md</c> with the counts, the failures grouped by control and path, and for each
/// group its cases with their repro, the property path and both values.
/// </summary>
internal static class ConformanceReport
{
    private const int ReprosPerGroup = 3;

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static async Task<string> WriteAsync(ImmutableArray<CaseResult> results, string directory, TimeSpan took)
    {
        Directory.CreateDirectory(directory);
        var json = results.Where(static r => r.Status != "pass").Select(static r => new
        {
            id = r.Case.Id,
            status = r.Status,
            summary = r.Case.Summary,
            control = r.Case.Control.Type,
            parent = r.Case.Parent.Name,
            width = r.Case.Width,
            source = r.Case.Source,
            content = r.Case.ContentKind,
            sets = r.Case.Assignments.Select(static a => a.ToString()),
            failures = r.Failures.Select(static d => new { element = d.Element, path = d.Path, desktop = d.Desktop, web = d.Web }),
            limited = r.Limited.Select(static l => new { element = l.Divergence.Element, path = l.Divergence.Path, desktop = l.Divergence.Desktop, web = l.Divergence.Web, limit = l.Limit.Id }),
            unheld = r.Unheld,
            minimal = r.Minimal?.Summary,
            repro = (r.Minimal ?? r.Case).Repro(),
            html = r.Html,
        });
        await File.WriteAllTextAsync(Path.Combine(directory, "conformance.json"), JsonSerializer.Serialize(json, Indented));
        var minimal = results.Select(static r => r.Minimal ?? (r.Status == "fail" ? r.Case : null)).OfType<ConformanceCase>().DistinctBy(static c => c.Summary, StringComparer.Ordinal).Select(static c => new
        {
            id = c.Id + "-m",
            control = c.Control.Type,
            xaml = c.Control.Xaml,
            height = c.Control.Height,
            parent = c.Parent.Name == "custom" ? c.Parent.Xaml : c.Parent.Name,
            width = c.Width,
            content = c.ContentKind,
            source = c.Source,
            sets = c.Assignments.Select(static a => a.ToString()),
        });
        await File.WriteAllTextAsync(Path.Combine(directory, "minimal.json"), JsonSerializer.Serialize(minimal, Indented));
        await File.WriteAllTextAsync(Path.Combine(directory, "open.json"), JsonSerializer.Serialize(OpenDivergences.Of(results), Indented));
        var summary = Summary(results, took);
        await File.WriteAllTextAsync(Path.Combine(directory, "conformance.md"), Markdown(results, summary));
        return summary;
    }

    public static string Summary(ImmutableArray<CaseResult> results, TimeSpan took)
    {
        var counts = results.GroupBy(static r => r.Status).ToImmutableDictionary(static g => g.Key, static g => g.Count(), StringComparer.Ordinal);
        var failing = results.Where(static r => r.Status == "fail").SelectMany(static r => r.Failures.Select(d => (r.Case.Control.Type, d.Path))).GroupBy(static f => f)
            .OrderByDescending(static g => g.Count()).Take(12).Select(static g => $"{g.Key.Type} {g.Key.Path} ({g.Count()})");
        return string.Create(CultureInfo.InvariantCulture, $"{results.Length} cases in {took.TotalSeconds:0} s: {counts.GetValueOrDefault("pass")} pass, {counts.GetValueOrDefault("fail")} fail, {counts.GetValueOrDefault("limit")} limit, {counts.GetValueOrDefault("harness")} harness")
            + (counts.ContainsKey("fail") ? Environment.NewLine + "Most failing: " + string.Join("; ", failing) : string.Empty)
            + string.Concat(results.Where(static r => r.Status is "fail" or "harness").Take(5).Select(static r => Environment.NewLine + Environment.NewLine + Case(r)));
    }

    private static string Markdown(ImmutableArray<CaseResult> results, string summary)
    {
        var text = new StringBuilder("# Conformance run\n\n").Append(summary.Split(Environment.NewLine)[0]).Append("\n\n");
        text.Append("| Control | Path | Cases |\n| --- | --- | --- |\n");
        var groups = results.Where(static r => r.Status is "fail" or "harness")
            .SelectMany(static r => (r.Status == "harness" ? ["harness"] : r.Failures.Select(static d => d.Path).Distinct()).Select(path => (r.Case.Control.Type, Path: path, Result: r)))
            .GroupBy(static f => (f.Type, f.Path)).OrderBy(static g => g.Key.Type, StringComparer.Ordinal).ThenBy(static g => g.Key.Path, StringComparer.Ordinal).ToImmutableArray();
        foreach (var group in groups)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {group.Key.Type} | {group.Key.Path} | {group.Count()} |\n");
        }

        foreach (var group in groups)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n## {group.Key.Type}: {group.Key.Path}\n\n");
            foreach (var (_, _, result) in group.Take(ReprosPerGroup))
            {
                text.Append(Case(result)).Append('\n');
            }
        }

        var limited = results.SelectMany(static r => r.Limited).GroupBy(static l => l.Limit.Id).OrderBy(static g => g.Key, StringComparer.Ordinal).ToImmutableArray();
        if (!limited.IsEmpty)
        {
            text.Append("\n## Limits\n\n| Limit | Divergences | Documented |\n| --- | --- | --- |\n");
            foreach (var limit in limited)
            {
                text.Append(CultureInfo.InvariantCulture, $"| {limit.Key} | {limit.Count()} | {limit.First().Limit.Doc} |\n");
            }
        }

        return text.ToString();
    }

    private static string Case(CaseResult result) =>
        $"`{result.Case.Id}` {result.Case.Summary}\n\n"
        + (result.Minimal is { } minimal ? $"Minimal: {minimal.Summary}\n\n" : string.Empty)
        + string.Concat(result.Failures.Select(static d => $"- {d}\n"))
        + string.Concat(result.Unheld.Select(static u => $"- harness: {u}\n"))
        + $"\n```xml\n{(result.Minimal ?? result.Case).Repro()}\n```\n";
}
