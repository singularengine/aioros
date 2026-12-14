using System.Net;
using System.Text.RegularExpressions;

namespace Aioros.Cli.Tests.Production;

public sealed partial class ProductionAppTests
{
    private static readonly (string Route, string[] Presses, string[] Shows)[] DispatchWalks =
    [
        ("/", ["Quarter", "East", "Show all activity", "Read announcement"], ["last quarter", "Show less activity", "winter schedule"]),
        ("/inventory", ["Pumps", "Low", "Show as list", "Next suppliers", "Next restocks", "SKU-019", "Check SKU-019", "Stock tab", "View photo"], ["Group by category", "Page 2 of 4", "Uncheck SKU-019", "1 checked", "on hand (Low)", "Photo of the selected part"]),
        ("/orders", ["Scheduled", "Raise priority", "Placed this week", "Order 1013", "Mark 1013", "Cancel marked"], ["Priority Normal and up", "Placed from 2026-11-24", "Order 1013 for", "1 marked", "Cancel the marked orders?"]),
        ("/orders/1001", ["Timeline tab", "Newest first", "Next events", "Add note"], ["Oldest first", "Page 2 of 3", "New note"]),
        ("/technicians", ["Next skill", "Show off duty", "Early starters", "Dee", "Pin Dee", "Week view", "Assign an order"], ["Skill: Appliances", "Hide off duty", "Starts before 08:30", "Unpin Dee", "This week", "Order number"]),
        ("/reports", ["Quarter report", "Group by region", "Skip weekends", "Pick a day", "Export report", "PDF"], ["Period: Quarter", "Show days", "Include weekends", "Day 2026-11-27", "Format: Pdf"]),
    ];

    [Fact]
    [Trait("AC", "PRODUCTION-38")]
    public async Task AFixtureAppsKeptPageStateSurvivesPostsInProductionAsync()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The server is stopped with SIGTERM, so its off-plan log is complete.");
        var cancellation = TestContext.Current.CancellationToken;
        var work = Directory.CreateTempSubdirectory("aioros-dispatch-");
        try
        {
            var app = Path.Combine(work.FullName, "app");
            var published = await DotnetAsync(Root(AppContext.BaseDirectory), "publish", Path.Combine(Root(AppContext.BaseDirectory), "tests", "Apps", "Dispatch", "Dispatch", "Dispatch.csproj"), "-c", "Release", "-o", app, "-nologo", "--disable-build-servers");
            Assert.True(published.Exit == 0, published.Output);
            var precompiled = await DotnetAsync(app, Path.Combine(app, "Dispatch.dll"), "--precompile=" + Path.Combine(app, "aioros.plans.json"));
            Assert.True(precompiled.Exit == 0, precompiled.Output);

            var log = Path.Combine(work.FullName, "offplan.log");
            using var server = Start(app, "Dispatch.dll", ("AIOROS_OFFPLAN_LOG", log));
            var origin = await ListeningAsync(server, cancellation);
            using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
            using var client = new HttpClient(handler) { BaseAddress = new Uri(origin) };
            var answers = new List<(string Route, string Body)>();
            var firsts = new List<string>();
            foreach (var (route, presses, _) in DispatchWalks)
            {
                var body = await client.GetStringAsync(new Uri(route, UriKind.Relative), cancellation);
                firsts.Add(body);
                foreach (var press in presses)
                {
                    using var answer = await DispatchPressAsync(client, route, body, press, null, cancellation);
                    Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
                    body = await answer.Content.ReadAsStringAsync(cancellation);
                }

                answers.Add((route, WebUtility.HtmlDecode(body)));
            }

            var reports = answers[^1].Body;
            var sealedState = DispatchInputs(reports)["_k"];
            using var tampered = await DispatchPressAsync(client, "/reports", reports, "Export now", sealedState[..^4] + "AAAA", cancellation);
            using var plain = await DispatchPressAsync(client, "/reports", reports, "Export now", "{\"0\":\"Quarter\"}", cancellation);
            await StopAsync(server);

            Assert.Contains("Precompiled 6 of 6 pages", precompiled.Output, StringComparison.Ordinal);
            Assert.All(answers, answer => Assert.All(DispatchWalks.Single(walk => walk.Route == answer.Route).Shows, shown => Assert.Contains(shown, answer.Body, StringComparison.Ordinal)));
            Assert.All(firsts, static first => Assert.DoesNotContain("name=\"_k\"", first, StringComparison.Ordinal));
            Assert.All(answers, static answer => Assert.DoesNotContain("name=\"_s0\"", answer.Body, StringComparison.Ordinal));
            Assert.DoesNotContain("Quarter", sealedState, StringComparison.Ordinal);
            Assert.Equal((HttpStatusCode.SeeOther, HttpStatusCode.SeeOther), (tampered.StatusCode, plain.StatusCode));
            var posts = (await File.ReadAllLinesAsync(log, cancellation)).Select(static line => line.Split('\t')).Where(static line => line[1] == "POST" && line[^1] != "409").ToList();
            Assert.Equal(DispatchWalks.Sum(static walk => walk.Presses.Length) + 2, posts.Count);
            Assert.All(posts, static post => Assert.Contains(post[2], (string[])["plan", "engine"]));
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static async Task<HttpResponseMessage> DispatchPressAsync(HttpClient client, string route, string body, string press, string? state, CancellationToken cancellationToken)
    {
        var fields = DispatchInputs(body);
        if (state is not null)
        {
            fields["_k"] = state;
        }

        fields["_btn"] = DispatchButtons().Matches(body).Select(static match => (Value: WebUtility.HtmlDecode(match.Groups["value"].Value), Text: WebUtility.HtmlDecode(DispatchTags().Replace(match.Groups["content"].Value, string.Empty)).Trim()))
            .First(button => button.Text == press).Value;
        using var form = new FormUrlEncodedContent(fields);
        var answer = await client.PostAsync(new Uri(route, UriKind.Relative), form, cancellationToken);
        if (answer.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Select(static cookie => DispatchVisitor().Match(cookie)).FirstOrDefault(static match => match.Success) is { } issued)
        {
            client.DefaultRequestHeaders.Remove("Cookie");
            client.DefaultRequestHeaders.Add("Cookie", issued.Value);
        }

        return answer;
    }

    private static Dictionary<string, string> DispatchInputs(string body) =>
        DispatchInput().Matches(body).Select(static match => match.Value)
            .Where(static input => DispatchName().Match(input).Groups[1].Value is { Length: > 0 } name && name != "_btn" && !(input.Contains("type=\"checkbox\"", StringComparison.Ordinal) && !input.Contains(" checked", StringComparison.Ordinal)))
            .GroupBy(static input => DispatchName().Match(input).Groups[1].Value, StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => WebUtility.HtmlDecode(DispatchValue().Match(group.First()).Groups[1].Value), StringComparer.Ordinal);

    [GeneratedRegex("aioros-visitor=[0-9a-f]{32}")]
    private static partial Regex DispatchVisitor();

    [GeneratedRegex("<input\\b[^>]*>")]
    private static partial Regex DispatchInput();

    [GeneratedRegex("\\bname=\"([^\"]*)\"")]
    private static partial Regex DispatchName();

    [GeneratedRegex("\\bvalue=\"([^\"]*)\"")]
    private static partial Regex DispatchValue();

    [GeneratedRegex("<button\\b[^>]*?name=\"_btn\"[^>]*?value=\"(?<value>[^\"]*)\"[^>]*>(?<content>.*?)</button>", RegexOptions.Singleline)]
    private static partial Regex DispatchButtons();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex DispatchTags();
}
