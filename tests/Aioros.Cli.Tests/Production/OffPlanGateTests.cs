using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;

namespace Aioros.Cli.Tests.Production;

public sealed partial class ProductionAppTests
{
    private const int CrawledPages = 60;

    [Theory(Timeout = 1_200_000)]
    [Trait("AC", "PRODUCTION-46")]
    [InlineData("Gallery", "Gallery")]
    [InlineData("Showcase", "Showcase")]
    public async Task ASamplesCrawlStaysOnItsPlansAsync(string folder, string app)
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The server is stopped with SIGTERM, so its off-plan log is complete.");
        var cancellation = TestContext.Current.CancellationToken;
        var repository = Root(AppContext.BaseDirectory);
        var floor = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(repository, "bench", "offplan", "floor.json"), cancellation)).GetProperty(app);
        var work = Directory.CreateTempSubdirectory("aioros-offplan-");
        try
        {
            var published = Path.Combine(work.FullName, "app");
            var log = Path.Combine(work.FullName, "offplan.tsv");
            var publish = await DotnetAsync(repository, "publish", Path.Combine(repository, "samples", folder, app, app + ".csproj"), "-c", "Release", "-o", published, "-nologo", "--disable-build-servers");
            Assert.True(publish.Exit == 0, publish.Output);
            var precompiled = await DotnetAsync(published, Path.Combine(published, app + ".dll"), "--precompile=" + Path.Combine(published, "aioros.plans.json"));
            Assert.True(precompiled.Exit == 0, Planless(precompiled.Output));

            using var server = Start(published, app + ".dll", ("AIOROS_OFFPLAN_LOG", log), ("Logging__LogLevel__Aioros", "Information"));
            var origin = await WarmedAsync(server, Converts(await File.ReadAllTextAsync(Path.Combine(published, "aioros.plans.json"), cancellation)), cancellation);
            using var handler = new HttpClientHandler { CookieContainer = new CookieContainer() };
            using var client = new HttpClient(handler) { BaseAddress = new Uri(origin), Timeout = Timeout.InfiniteTimeSpan };
            var (pages, posts) = await OffPlanCrawl.RunAsync(client, CrawledPages, cancellation);
            server.Refresh();
            var peak = server.PeakWorkingSet64 / (1024 * 1024);
            await StopAsync(server);
            var lines = (await File.ReadAllLinesAsync(log, cancellation)).Select(static line => line.Split('\t')).ToList();
            var engine = lines.Where(static line => line[2] == "engine").ToList();
            var share = lines.Count == 0 ? 0 : 100.0 * (lines.Count - engine.Count) / lines.Count;
            var report = $"{app}: {pages} pages, {posts} posts, {lines.Count} page requests, {share.ToString("0.0", CultureInfo.InvariantCulture)}% on the plan, {engine.Count} answered by the engine, {peak} MB at the server's peak:\n"
                + string.Join('\n', engine.GroupBy(static line => string.Join(' ', line[0], line[1], line[3], line.ElementAtOrDefault(6) ?? "-"), StringComparer.Ordinal).OrderBy(static group => group.Key, StringComparer.Ordinal).Select(static group => $"  {group.Count()} x {group.Key}"));

            Assert.True(lines.Count >= floor.GetProperty("requests").GetInt32(), report);
            Assert.True(share >= floor.GetProperty("planPercent").GetDouble(), report);
            Assert.True(engine.Count <= floor.GetProperty("engine").GetInt32(), report);
            Assert.True(peak <= floor.GetProperty("peakMB").GetInt32(), report);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static string Planless(string output) =>
        string.Join('\n', output.Split('\n').Where(static line => !line.StartsWith("info: ", StringComparison.Ordinal) && !line.StartsWith("      ", StringComparison.Ordinal)).TakeLast(100));

    private static bool Converts(string plans) =>
        plans.Contains("\"k\":\"convert\"", StringComparison.Ordinal) || plans.Contains("\"k\":\"multi\"", StringComparison.Ordinal);

    private static async Task<string> WarmedAsync(Process server, bool converts, CancellationToken cancellationToken)
    {
        string? origin = null;
        var (warmed, rendered) = (false, !converts);
        while (await server.StandardOutput.ReadLineAsync(cancellationToken) is { } line)
        {
            origin ??= Listening().Match(line) is { Success: true } match ? match.Groups["origin"].Value : null;
            warmed |= line.Contains("Warm-up finished", StringComparison.Ordinal);
            rendered |= ConverterPage().IsMatch(line);
            if (origin is not null && warmed && rendered)
            {
                _ = server.StandardOutput.ReadToEndAsync(cancellationToken);
                return origin;
            }
        }

        throw new InvalidOperationException("The app ended before its warm-up finished: " + await server.StandardError.ReadToEndAsync(cancellationToken));
    }

    [System.Text.RegularExpressions.GeneratedRegex("rendered .* after it started|could not render a page")]
    private static partial System.Text.RegularExpressions.Regex ConverterPage();
}
