using System.Net;
using System.Text.Json;

namespace Aioros.Cli.Tests.Production;

public sealed partial class ProductionAppTests
{
    private static readonly string[] Marks = ["AiorosReferencedSource", "AiorosReferencedProject"];

    private static readonly string[] Effects = ["Saved", "Added 1", "Page 2", "Native", "Opened Lamp", "Opened Desk"];

    [Fact]
    [Trait("AC", "PRODUCTION-40")]
    public async Task ViewModelsOfAReferencedProjectPostOnThePlanAsync()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The server is stopped with SIGTERM, so its off-plan log is complete.");
        var cancellation = TestContext.Current.CancellationToken;
        var repository = Root(AppContext.BaseDirectory);
        var project = Path.Combine(repository, "tests", "Apps", "ToolkitModels", "ToolkitModels", "ToolkitModels.csproj");
        var work = Directory.CreateTempSubdirectory("aioros-toolkit-models-");
        try
        {
            var app = Path.Combine(work.FullName, "app");
            var log = Path.Combine(work.FullName, "offplan.tsv");
            var published = await DotnetAsync(repository, "publish", project, "-c", "Release", "-o", app, "-nologo", "--disable-build-servers");
            Assert.True(published.Exit == 0, published.Output);
            var precompiled = await DotnetAsync(app, Path.Combine(app, "ToolkitModels.dll"), "--precompile=" + Path.Combine(app, "aioros.plans.json"));
            Assert.True(precompiled.Exit == 0, precompiled.Output);
            var passed = await ReferencedSourcesAsync(repository, project, "true");
            var withheld = await ReferencedSourcesAsync(repository, project, "false");

            using var server = Start(app, "ToolkitModels.dll", ("AIOROS_OFFPLAN_LOG", log));
            var origin = await ListeningAsync(server, cancellation);
            using var client = new HttpClient { BaseAddress = new Uri(origin) };
            var home = await client.GetStringAsync(new Uri("/", UriKind.Relative), cancellation);
            var fields = Inputs().Matches(home).ToDictionary(input => input.Groups["name"].Value, input => WebUtility.HtmlDecode(input.Groups["value"].Value), StringComparer.Ordinal);
            var answers = new List<(HttpStatusCode Status, string Body)>();
            foreach (var button in Button().Matches(home).Select(match => WebUtility.HtmlDecode(match.Groups["value"].Value)))
            {
                using var form = new FormUrlEncodedContent(new Dictionary<string, string>(fields, StringComparer.Ordinal) { ["_btn"] = button });
                using var post = await client.PostAsync(new Uri("/", UriKind.Relative), form, cancellation);
                answers.Add((post.StatusCode, await post.Content.ReadAsStringAsync(cancellation)));
            }

            await StopAsync(server);
            var lines = (await File.ReadAllLinesAsync(log, cancellation)).Select(line => line.Split('\t')).Where(line => line[1] == "POST" && line[5] == "200").ToList();

            Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.Status));
            Assert.Equal(Effects, answers.Select((answer, index) => answer.Body.Contains(Effects[index], StringComparison.Ordinal) ? Effects[index] : answer.Body));
            Assert.Equal(["plan", "plan", "plan", "engine command-not-proven", "plan", "plan"], lines.Select(line => line[2] + (line[3] == "-" ? string.Empty : " " + line[3])));
            Assert.Contains(passed, item => item.Kind == "AiorosReferencedSource" && item.Path.EndsWith(Path.Combine("ToolkitModels.Modules", "ShopModel.cs"), StringComparison.Ordinal) && item.Project.EndsWith("ToolkitModels.Modules.csproj", StringComparison.Ordinal));
            Assert.Contains(passed, item => item.Kind == "AiorosReferencedSource" && item.Path.EndsWith("ToolkitModels.Modules.GlobalUsings.g.cs", StringComparison.Ordinal));
            var arguments = Assert.Single(passed, item => item.Kind == "AiorosReferencedProject" && item.Project.EndsWith("ToolkitModels.Modules.csproj", StringComparison.Ordinal));
            var argumentLines = await File.ReadAllLinesAsync(arguments.Path, cancellation);
            Assert.Contains(argumentLines, line => line.StartsWith("/define:", StringComparison.Ordinal) && line["/define:".Length..].Split(';').Contains("NATIVE"));
            Assert.Contains(argumentLines, line => line.StartsWith("/reference:", StringComparison.Ordinal) && line.EndsWith("CommunityToolkit.Mvvm.dll", StringComparison.Ordinal));
            Assert.DoesNotContain(passed, item => item.Project.StartsWith(Path.Combine(repository, "src") + Path.DirectorySeparatorChar, StringComparison.Ordinal));
            Assert.Empty(withheld);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "PRODUCTION-41")]
    public async Task BuildsThatCannotReadAReferencedProjectsSourcesLeaveThemOutAsync()
    {
        var repository = Root(AppContext.BaseDirectory);
        var project = Path.Combine(repository, "tests", "Apps", "ToolkitModels", "ToolkitModels", "ToolkitModels.csproj");
        var restored = await DotnetAsync(repository, "restore", project, "-nologo");
        Assert.True(restored.Exit == 0, restored.Output);

        var graph = await DotnetAsync(repository, "build", project, "-graph", "-isolate", "--no-restore", "-c", "Release", "-nologo", "--disable-build-servers");
        var alone = await ReferencedSourcesAsync(repository, project, "true", "-p:BuildProjectReferences=false");
        var graphed = await ReferencedSourcesAsync(repository, project, "true", "-p:IsGraphBuild=true");

        Assert.True(graph.Exit == 0, graph.Output);
        Assert.Empty(alone);
        Assert.Empty(graphed);
    }

    private static async Task<List<(string Kind, string Path, string Project)>> ReferencedSourcesAsync(string repository, string project, string passes, params string[] properties)
    {
        var items = await DotnetAsync(repository, [], ["msbuild", project, "-t:AiorosReferencedSources", "-getItem:AdditionalFiles", "-p:Configuration=Release", "-p:AiorosReferencedSources=" + passes, "-nologo", .. properties]);
        Assert.True(items.Exit == 0, items.Output);
        using var json = JsonDocument.Parse(items.Output[items.Output.IndexOf('{', StringComparison.Ordinal)..]);
        return [.. json.RootElement.GetProperty("Items").GetProperty("AdditionalFiles").EnumerateArray()
            .SelectMany(item => Marks
                .Where(kind => item.TryGetProperty(kind, out var marked) && marked.GetString() is { Length: > 0 })
                .Select(kind => (kind, item.GetProperty("FullPath").GetString()!, item.GetProperty(kind).GetString()!)))];
    }

    private static async Task StopAsync(System.Diagnostics.Process server)
    {
        using var signal = System.Diagnostics.Process.Start("kill", ["-TERM", server.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
        await signal.WaitForExitAsync(TestContext.Current.CancellationToken);
        await server.WaitForExitAsync(TestContext.Current.CancellationToken);
    }
}
