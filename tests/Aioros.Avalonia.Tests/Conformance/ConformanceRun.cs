using System.Collections.Immutable;
using System.Globalization;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>What a case came to: the divergences no limit covers, those a limit covers, and the values the desktop did not hold.</summary>
internal sealed record CaseResult(ConformanceCase Case, ImmutableArray<Divergence> Failures, ImmutableArray<(Divergence Divergence, Limit Limit)> Limited, ImmutableArray<string> Unheld)
{
    /// <summary>Whether the case itself is wrong: it does not render, or the desktop holds none of the values it sets, so nothing it shows is compared.</summary>
    public bool Harness { get; init; }

    /// <summary>The case with the fewest assignments that still makes its first divergence (<see cref="Minimizer"/>), when one was found.</summary>
    public ConformanceCase? Minimal { get; init; }

    /// <summary>The web's markup of the case's frame.</summary>
    public string Html { get; init; } = string.Empty;

    /// <summary>
    /// <c>harness</c> when the case itself is wrong (<see cref="Harness"/>), <c>fail</c> on a divergence no limit covers,
    /// <c>limit</c> when limits cover all of them, else <c>pass</c>. A value the desktop does not hold because the control's
    /// own theme overrides it (a nested style of its theme) is listed in <see cref="Unheld"/> and the case still compared.
    /// </summary>
    public string Status => Harness ? "harness" : !Failures.IsEmpty ? "fail" : !Limited.IsEmpty ? "limit" : "pass";
}

/// <summary>A page of cases at one width: its XAML, the place of each case in it, its bound values and its height.</summary>
internal sealed record CasePage(int Number, int Width, int Height, string Xaml, ImmutableArray<CaseSpan> Spans, ConformancePage Model);

/// <summary>
/// Runs cases page by page: each page realized in headless Avalonia on the engine's thread, then read in Chromium, a few
/// pages at a time so the browser reads one while Avalonia realizes the next; every case compared on its own.
/// </summary>
internal static class ConformanceRun
{
    private const int MostCases = 40;
    private const int MostHeight = 4800;
    private const int FirstFrameLine = 4;

    public static async Task<ImmutableArray<CaseResult>> RunAsync(EngineFixture fixture, IReadOnlyList<ConformanceCase> cases, ImmutableArray<Limit> limits, CancellationToken cancellationToken, ModuleAnswers? answers = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        await using var web = await WebRender.StartAsync(answers);
        var pages = Pages(cases).ToImmutableArray();
        var results = new ImmutableArray<CaseResult>[pages.Length];
        await Parallel.ForEachAsync(pages, new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = cancellationToken }, async (page, token) =>
        {
            try
            {
                results[page.Number] = await PageAsync(fixture, web, page, $"page-{page.Number}", limits, token);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                var alone = new List<CaseResult>();
                foreach (var span in page.Spans)
                {
                    alone.AddRange(page.Spans.Length > 1 ? await AloneAsync(fixture, web, span.Case, page.Number, limits, token) : [Unrendered(span.Case, error)]);
                }

                results[page.Number] = [.. alone];
            }
        });
        return [.. results.SelectMany(static page => page)];
    }

    /// <summary>A case on a page of its own, after its page failed to load or render: a failure of its own is a harness result naming the error.</summary>
    private static async Task<ImmutableArray<CaseResult>> AloneAsync(EngineFixture fixture, WebRender web, ConformanceCase test, int number, ImmutableArray<Limit> limits, CancellationToken cancellationToken)
    {
        try
        {
            return await PageAsync(fixture, web, Page(number, test.Width, [test]), $"page-{number}-{test.Id}", limits, cancellationToken);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return [Unrendered(test, error)];
        }
    }

    private static CaseResult Unrendered(ConformanceCase test, Exception error) =>
        new(test, [], [], [$"the case does not render: {error.GetType().Name}: {error.Message.Split('\n')[0]}"]) { Harness = true };

    private static async Task<ImmutableArray<CaseResult>> PageAsync(EngineFixture fixture, WebRender web, CasePage page, string name, ImmutableArray<Limit> limits, CancellationToken cancellationToken)
    {
        var expected = page.Spans.Where(static s => s.Case.Applies).SelectMany(static s => s.Case.Assignments.Select(a => new ExpectedValue(s.Subject, a.Property, a.Value))).ToImmutableArray();
        var desktop = await fixture.Host.InvokeAsync(() => DesktopRender.Read(fixture.Sources, page.Xaml, $"Conformance/{name}.axaml", page.Model, page.Width, page.Height, expected), cancellationToken);
        var browser = await web.ReadAsync(desktop.Page, desktop.Body, page.Width, page.Height, [.. page.Spans.Select(static s => s.Frame)]);
        return [.. page.Spans.Select(span => Result(span, desktop, browser, limits))];
    }

    private static CaseResult Result(CaseSpan span, DesktopPage desktop, MeasuredPage web, ImmutableArray<Limit> limits)
    {
        var unheld = desktop.Unheld.Where(u => u.StartsWith(span.Subject + " ", StringComparison.Ordinal)).Select(u => u[(span.Subject.Length + 1)..]).ToImmutableArray();
        var html = web.Html.GetValueOrDefault(span.Frame) ?? string.Empty;
        if (span.Case.Applies && !span.Case.Assignments.IsEmpty && unheld.Length == span.Case.Assignments.Length)
        {
            return new CaseResult(span.Case, [], [], unheld) { Harness = true, Html = html };
        }

        var divergences = Comparison.Compare(span, desktop.Measured, web);
        var limited = divergences.Select(d => (Divergence: d, Limit: limits.FirstOrDefault(l => l.Covers(span.Case, d)))).ToImmutableArray();
        return new CaseResult(span.Case, [.. limited.Where(static l => l.Limit is null).Select(static l => l.Divergence)], [.. limited.Where(static l => l.Limit is not null).Select(static l => (l.Divergence, l.Limit!))], unheld) { Html = html };
    }

    /// <summary>The cases grouped by width into pages of at most <see cref="MostCases"/> frames and <see cref="MostHeight"/> pixels.</summary>
    public static IEnumerable<CasePage> Pages(IReadOnlyList<ConformanceCase> cases)
    {
        var number = 0;
        foreach (var width in cases.GroupBy(static c => c.Width))
        {
            var chunk = new List<ConformanceCase>();
            var height = 0;
            foreach (var test in width)
            {
                if (chunk.Count == MostCases || height + test.Control.Height > MostHeight)
                {
                    yield return Page(number++, width.Key, chunk);
                    (chunk, height) = ([], 0);
                }

                chunk.Add(test);
                height += test.Control.Height;
            }

            if (chunk.Count > 0)
            {
                yield return Page(number++, width.Key, chunk);
            }
        }
    }

    private static CasePage Page(int number, int width, List<ConformanceCase> cases)
    {
        var frames = new List<string>();
        var spans = ImmutableArray.CreateBuilder<CaseSpan>();
        foreach (var (test, index) in cases.Select(static (c, i) => (c, i)))
        {
            var (lines, subject) = test.Frame(index);
            var first = FirstFrameLine + frames.Count;
            spans.Add(new CaseSpan(test, index, first, first + lines.Length - 1, Place(first, lines[0]), Place(first + subject, lines[subject])));
            frames.AddRange(lines);
        }

        return new CasePage(number, width, cases.Sum(static c => c.Control.Height), ConformanceCase.Page(frames), spans.ToImmutable(), new ConformancePage { Cases = [.. cases.Select(static c => c.Values())] });
    }

    /// <summary>The place Avalonia's XAML loader records for the element a line opens: its line, and the column of its name.</summary>
    private static string Place(int line, string text) => string.Create(CultureInfo.InvariantCulture, $"{line},{text.IndexOf('<', StringComparison.Ordinal) + 2}");
}
