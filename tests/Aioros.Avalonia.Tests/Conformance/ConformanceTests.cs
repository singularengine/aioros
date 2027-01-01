using System.Collections.Immutable;
using System.Diagnostics;
using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Conformance;

public sealed class ConformanceTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "CONFORMANCE-01")]
    public async Task TheGateCasesHoldOnBothTargetsBeyondTheirLimitsAndOpenDivergencesAsync()
    {
        var full = Environment.GetEnvironmentVariable("AIOROS_CONFORMANCE") == "full";
        var only = Environment.GetEnvironmentVariable("AIOROS_CONFORMANCE_CONTROLS")?.Split(',');
        var explicitCases = Environment.GetEnvironmentVariable("AIOROS_CONFORMANCE_CASES");
        var matrix = await Matrix.ShippedAsync();
        var chosen = explicitCases is not null
            ? await matrix.ExplicitAsync(explicitCases)
            : matrix.Cases(full).AddRange(await matrix.ExplicitAsync(Path.Combine(AppContext.BaseDirectory, "Conformance", "findings.json")));
        var cases = chosen.Where(c => only is null || only.Contains(c.Control.Type, StringComparer.Ordinal)).ToImmutableArray();
        var clock = Stopwatch.StartNew();
        var limits = await Limit.ShippedAsync();
        var results = await ConformanceRun.RunAsync(fixture, cases, limits, TestContext.Current.CancellationToken);
        if (Environment.GetEnvironmentVariable("AIOROS_CONFORMANCE_MINIMIZE") == "1")
        {
            results = await Minimizer.MinimizeAsync(fixture, results, limits, TestContext.Current.CancellationToken);
        }

        var directory = Environment.GetEnvironmentVariable("AIOROS_CONFORMANCE_OUT") ?? Path.Combine(AppContext.BaseDirectory, "conformance");
        var summary = await ConformanceReport.WriteAsync(results, directory, clock.Elapsed);
        var (added, stale) = (await OpenDivergences.ShippedAsync()).Compare(results);
        var gated = !full && explicitCases is null && only is null;

        Assert.Empty(results.Where(static r => r.Status == "harness").Select(static r => r.Case.Summary));
        Assert.True(!gated || (added.IsEmpty && stale.IsEmpty), $"{summary}\nNew divergences (fix them, or record a limit):\n{string.Join('\n', added)}\nOpen divergences that hold now (remove them from open.json):\n{string.Join('\n', stale)}\nReport: {directory}");
    }

    [Fact]
    [Trait("AC", "CONFORMANCE-02")]
    public void TheFullMatrixCoversEveryPairOfValuesAndTheGateEveryValue()
    {
        int[] sizes = [11, 2, 3, 5, 4, 4, 3];
        var pairs = CoveringArrays.Pairs(sizes);
        var each = CoveringArrays.Each(sizes);

        var missing = from a in Enumerable.Range(0, sizes.Length)
                      from b in Enumerable.Range(a + 1, sizes.Length - a - 1)
                      from va in Enumerable.Range(0, sizes[a])
                      from vb in Enumerable.Range(0, sizes[b])
                      where !pairs.Any(row => row[a] == va && row[b] == vb)
                      select (a, b, va, vb);
        Assert.Empty(missing);
        Assert.All(Enumerable.Range(0, sizes.Length), f => Assert.Equal(Enumerable.Range(0, sizes[f]), each.Select(row => row[f]).Distinct().Order()));
        Assert.Equal(sizes.Max(), each.Length);
        Assert.Equal(pairs, CoveringArrays.Pairs(sizes));
        Assert.InRange(pairs.Length, sizes[0] * 5, sizes[0] * 5 * 2);
    }

    [Fact]
    [Trait("AC", "CONFORMANCE-03")]
    public async Task ADivergenceBeyondItsToleranceIsReportedWithItsPathValuesAndReproAsync()
    {
        var matrix = await Matrix.ShippedAsync();
        var test = matrix.Cases(full: false).First(static c => c.Control.Type == "Button");
        var page = ConformanceRun.Pages([test]).Single();
        var span = page.Spans.Single();
        static MeasuredPage Page(string frame, string subject, double width) => new(
            [new MeasuredElement(frame, "Border", new Box(0, 0, 400, 120), new Box(0, 0, 400, 120), true, 0, false), new MeasuredElement(subject, "Button", new Box(10, 10, width, 32), new Box(10, 10, width, 32), true, 0, false)],
            [],
            new Pixels(0, 0, []));

        var within = Comparison.Compare(span, Page(span.Frame, span.Subject, 80), Page(span.Frame, span.Subject, 80 + Tolerances.Edge));
        var beyond = Comparison.Compare(span, Page(span.Frame, span.Subject, 80), Page(span.Frame, span.Subject, 80 + Tolerances.Edge + 0.5));

        Assert.Empty(within);
        var divergence = Assert.Single(beyond);
        Assert.Equal(("Button", "box", "10,10 80x32", "10,10 82.5x32"), (divergence.Element, divergence.Path, divergence.Desktop, divergence.Web));
        Assert.Contains("<Button", test.Repro(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "CONFORMANCE-06")]
    public async Task AKeyPointsColorOnADrawingsAntialiasedEdgeIsComparedWithThePixelsAroundItAsync()
    {
        var matrix = await Matrix.ShippedAsync();
        var test = matrix.Cases(full: false).First(static c => c.Control.Type == "Button");
        var span = ConformanceRun.Pages([test]).Single().Spans.Single();
        static Pixels Drawn(int from, byte edge)
        {
            var bgra = new byte[400 * 120 * 4];
            for (var at = 0; at < 400 * 120; at++)
            {
                var value = (at % 400) switch { var x when x < from => (byte)255, var x when x == from => edge, _ => (byte)0 };
                (bgra[(at * 4) + 0], bgra[(at * 4) + 1], bgra[(at * 4) + 2], bgra[(at * 4) + 3]) = (value, value, value, 255);
            }

            return new Pixels(400, 120, bgra);
        }

        MeasuredPage Page(Pixels pixels) => new(
            [new MeasuredElement(span.Frame, "Border", new Box(0, 0, 400, 120), new Box(0, 0, 400, 120), true, 0, false), new MeasuredElement(span.Subject, "Button", new Box(10, 10, 80, 32), new Box(10, 10, 80, 32), true, 0, false)],
            [],
            pixels);

        var onEdge = Comparison.Compare(span, Page(Drawn(50, 0x9f)), Page(Drawn(50, 0x7f)));
        var inside = Comparison.Compare(span, Page(Drawn(45, 0)), Page(Drawn(50, 0x7f)));

        Assert.DoesNotContain(onEdge, static d => d.Path.StartsWith("color.", StringComparison.Ordinal));
        Assert.Equal(
            [("Button", "color.center", "#000000", "#7f7f7f"), ("Button", "color.top", "#000000", "#7f7f7f")],
            inside.Where(static d => d.Path.StartsWith("color.", StringComparison.Ordinal)).Select(static d => (d.Element, d.Path, d.Desktop, d.Web)));
    }

    [Fact]
    [Trait("AC", "CONFORMANCE-07")]
    public async Task APageIsReadOnceItsScriptsModulesHaveLoadedAndAPageWhoseModulesDoNotLoadIsAHarnessCaseAsync()
    {
        var matrix = await Matrix.ShippedAsync();
        var tests = matrix.Written("""[{"id":"fitted","control":"Viewbox","parent":"stack-h","width":1600,"content":"long","source":"style","sets":["Width=150","MinWidth=260","MinHeight=70","HorizontalAlignment=Right","VerticalAlignment=Stretch","Margin=10,4","ClipToBounds=True"]}]""");
        static bool Fit(string path) => path.Contains("/fit/", StringComparison.Ordinal);
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var asked = 0;

        var held = await ConformanceRun.RunAsync(fixture, tests, [], TestContext.Current.CancellationToken, new ModuleAnswers
        {
            Answer = async path =>
            {
                if (Fit(path))
                {
                    await waiting.Task;
                }

                return true;
            },
            Reading = () => waiting.TrySetResult(),
        });
        var refusedOnce = await ConformanceRun.RunAsync(fixture, tests, [], TestContext.Current.CancellationToken, new ModuleAnswers
        {
            Answer = path => Task.FromResult(!Fit(path) || Interlocked.Increment(ref asked) > 1),
        });
        var refused = await ConformanceRun.RunAsync(fixture, tests, [], TestContext.Current.CancellationToken, new ModuleAnswers
        {
            Answer = path => Task.FromResult(!Fit(path)),
        });

        Assert.Equal("pass", Assert.Single(held).Status);
        Assert.Equal("pass", Assert.Single(refusedOnce).Status);
        var unloaded = Assert.Single(refused);
        Assert.Equal("harness", unloaded.Status);
        Assert.Empty(unloaded.Failures);
        Assert.Matches("^the case does not render: InvalidOperationException: the page's modules did not load: \\.\\./fit/[^/]+\\.js$", Assert.Single(unloaded.Unheld));
    }

    [Fact]
    [Trait("AC", "CONFORMANCE-04")]
    public async Task ALimitCoversOnlyTheDivergenceItNamesAndPointsAtItsDocumentAsync()
    {
        var matrix = await Matrix.ShippedAsync();
        var limits = await Limit.ShippedAsync();
        var test = matrix.Cases(full: false).First(static c => c.Control.Type == "DatePicker");
        var limit = new Limit("probe", "DatePicker", "text.missing", null, null, null, null, null, null, "probe", "docs/parity.md#known-differences");
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

        Assert.True(limit.Covers(test, new Divergence("text \"11\"", "text.missing", "13x17", "not shown")));
        Assert.False(limit.Covers(test, new Divergence("DatePicker", "box", "0,0 296x32", "0,0 296x28")));
        Assert.All(limits, l => Assert.True(File.Exists(Path.Combine(root, l.Doc.Split('#')[0])) && l.Reason.Length > 0, l.Id));
    }
}
