using System.Net;

namespace Aioros.Cli.Tests.Production;

public sealed partial class ProductionAppTests
{
    [Fact]
    [Trait("AC", "PRODUCTION-44")]
    public async Task ACommandThatAddsAToastShowsItOnTheWebAsync()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The server is stopped with SIGTERM, so its off-plan log is complete.");
        var cancellation = TestContext.Current.CancellationToken;
        var repository = Root(AppContext.BaseDirectory);
        var project = Path.Combine(repository, "tests", "Apps", "Notices", "Notices", "Notices.csproj");
        var work = Directory.CreateTempSubdirectory("aioros-notices-");
        try
        {
            var app = Path.Combine(work.FullName, "app");
            var log = Path.Combine(work.FullName, "offplan.tsv");
            var published = await DotnetAsync(repository, "publish", project, "-c", "Release", "-o", app, "-nologo", "--disable-build-servers");
            Assert.True(published.Exit == 0, published.Output);
            var precompiled = await DotnetAsync(app, Path.Combine(app, "Notices.dll"), "--precompile=" + Path.Combine(app, "aioros.plans.json"));
            Assert.True(precompiled.Exit == 0, precompiled.Output);

            using var server = Start(app, "Notices.dll", ("AIOROS_OFFPLAN_LOG", log));
            var origin = await ListeningAsync(server, cancellation);
            using var client = new HttpClient { BaseAddress = new Uri(origin) };
            var answers = new List<string>();
            foreach (var path in (string[])["/", "/plain"])
            {
                var page = await client.GetStringAsync(new Uri(path, UriKind.Relative), cancellation);
                var fields = Inputs().Matches(page).ToDictionary(input => input.Groups["name"].Value, input => WebUtility.HtmlDecode(input.Groups["value"].Value), StringComparer.Ordinal);
                foreach (var button in Button().Matches(page).Select(match => WebUtility.HtmlDecode(match.Groups["value"].Value)))
                {
                    using var form = new FormUrlEncodedContent(new Dictionary<string, string>(fields, StringComparer.Ordinal) { ["_btn"] = button });
                    using var post = await client.PostAsync(new Uri(path, UriKind.Relative), form, cancellation);
                    Assert.Equal(HttpStatusCode.OK, post.StatusCode);
                    answers.Add(await post.Content.ReadAsStringAsync(cancellation));
                }
            }

            await StopAsync(server);
            var lines = (await File.ReadAllLinesAsync(log, cancellation)).Select(line => line.Split('\t')).Where(line => line[1] == "POST" && line[5] == "200").ToList();

            Assert.Equal(3, answers.Count);
            Assert.Matches("<div popover=\"manual\" class=\"notice[^\"]*\"[^>]*>.*Event has been created", answers[0]);
            Assert.Equal([false, true, true], answers.Select(answer => answer.Contains(">Saved<", StringComparison.Ordinal)));
            Assert.Equal(["/ engine notices", "/ engine notices", "/plain plan"], lines.Select(line => line[0] + " " + line[2] + (line[3] == "-" ? string.Empty : " " + line[3])));
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }
}
