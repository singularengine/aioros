using System.Collections.Immutable;
using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>
/// The smallest set of a failing case's assignments that still makes its first divergence (the same path on the same
/// element), so its repro holds only what matters and failures with one cause group under one signature: first the case
/// with nothing set and each assignment alone, then each pair; a case none of them reproduces keeps all its assignments.
/// Variants many cases share are run once, as zeller's delta debugging reduces a failing input (Zeller and Hildebrandt,
/// "Simplifying and Isolating Failure-Inducing Input", IEEE TSE 2002) with the first rounds of its <c>ddmin</c>.
/// </summary>
internal static class Minimizer
{
    public static async Task<ImmutableArray<CaseResult>> MinimizeAsync(EngineFixture fixture, ImmutableArray<CaseResult> results, ImmutableArray<Limit> limits, CancellationToken cancellationToken)
    {
        var failing = results.Where(static r => r.Status == "fail" && r.Case.Assignments.Length > 1).ToImmutableArray();
        var minimal = new Dictionary<string, ConformanceCase>(StringComparer.Ordinal);
        foreach (var size in new[] { 0, 1, 2 })
        {
            var open = failing.Where(r => !minimal.ContainsKey(r.Case.Id) && (size < 2 || r.Case.Assignments.Length > 2)).ToImmutableArray();
            var variants = open.ToImmutableDictionary(static r => r.Case.Id, r => Subsets(r.Case, size).ToImmutableArray(), StringComparer.Ordinal);
            var unique = variants.Values.SelectMany(static v => v).DistinctBy(static c => c.Summary, StringComparer.Ordinal).ToImmutableArray();
            var run = (await ConformanceRun.RunAsync(fixture, unique, limits, cancellationToken)).ToImmutableDictionary(static r => r.Case.Summary, StringComparer.Ordinal);
            foreach (var result in open)
            {
                var key = Key(result);
                if (variants[result.Case.Id].FirstOrDefault(v => run.TryGetValue(v.Summary, out var tried) && tried.Failures.Any(f => (f.Element, f.Path) == key)) is { } found)
                {
                    minimal[result.Case.Id] = found;
                }
            }
        }

        return [.. results.Select(r => minimal.TryGetValue(r.Case.Id, out var found) ? r with { Minimal = found } : r)];
    }

    private static (string Element, string Path) Key(CaseResult result) => result.Failures.OrderBy(f => f.Element == result.Case.Control.Type ? 0 : 1).Select(static f => (f.Element, f.Path)).First();

    private static IEnumerable<ConformanceCase> Subsets(ConformanceCase test, int size) => size switch
    {
        0 => [test with { Assignments = [] }],
        1 => test.Assignments.Select(a => test with { Assignments = [a] }),
        _ => test.Assignments.SelectMany((a, i) => test.Assignments.Skip(i + 1).Select(b => test with { Assignments = [a, b] })),
    };
}
