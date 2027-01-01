using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>Cases of the matrix written inline, each rendered by Avalonia and by Chromium and compared with no limit.</summary>
internal static class CaseHolds
{
    public static async Task HoldsAsync(EngineFixture fixture, IEnumerable<string> cases)
    {
        var matrix = await Matrix.ShippedAsync();
        var tests = matrix.Written($"[{string.Join(',', cases.Select((c, i) => c.Insert(1, $"\"id\":\"case-{i}\",")))}]");

        var results = await ConformanceRun.RunAsync(fixture, tests, [], TestContext.Current.CancellationToken);

        Assert.All(results, r => Assert.True(r.Failures.IsEmpty && r.Status != "harness", $"{r.Case.Summary}: {string.Join("; ", r.Failures)}\n{r.Case.Repro()}"));
    }
}
