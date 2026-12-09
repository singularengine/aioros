using System.Collections.Immutable;
using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;
using Aioros.Mcp;
using Aioros.Mcp.Preview;

namespace Aioros.Cli.Tests.Mcp;

public sealed class ServerTests
{
    private static readonly string[] Tools =
    [
        "app_info", "preview_start", "preview_stop", "preview_navigate", "list_routes", "list_engine_pages", "check_xaml", "render_route",
        "catalog_controls", "search_docs", "scaffold", "xaml_push", "xaml_patch", "xaml_get", "xaml_commit", "xaml_revert",
    ];

    [Fact]
    [Trait("AC", "MCP-01")]
    public async Task TheToolsAreServedOverStdioAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());

        var tools = await mcp.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);
        await mcp.CallAsync("xaml_push", new() { ["source"] = "Pages/Page.axaml", ["xaml"] = DesignedApp.Page("pushed") });
        await mcp.EndAsync();

        Assert.Equal(("aioros", "1.2.3"), (mcp.Client.ServerInfo?.Name, mcp.Client.ServerInfo?.Version));
        Assert.All(["xaml_push", "render_route", "xaml_commit"], tool => Assert.Contains(tool, mcp.Client.ServerInstructions ?? string.Empty, StringComparison.Ordinal));
        Assert.Equal(Tools.Order(StringComparer.Ordinal), tools.Select(static tool => tool.Name).Order(StringComparer.Ordinal));
        var annotations = tools.ToDictionary(static tool => tool.Name, static tool => tool.ProtocolTool.Annotations);
        Assert.All(["app_info", "list_routes", "list_engine_pages", "check_xaml", "render_route", "catalog_controls", "search_docs", "xaml_get"], tool => Assert.True(annotations[tool]?.ReadOnlyHint));
        Assert.All(["scaffold", "xaml_commit"], tool => Assert.True(annotations[tool]?.DestructiveHint));
        Assert.All(["xaml_push", "xaml_patch", "xaml_revert", "preview_start"], tool => Assert.False(annotations[tool]?.DestructiveHint));
        var lines = mcp.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.NotEmpty(lines);
        Assert.All(lines, line => Assert.Equal("2.0", JsonDocument.Parse(line).RootElement.GetProperty("jsonrpc").GetString()));
    }

    [Fact]
    [Trait("AC", "MCP-02")]
    public async Task TheAppIsDescribedAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());
        var nowhere = app.App with { Project = null };
        await using var lost = await McpHarness.ServeAsync(services => McpServers.AddAiorosTools(services, nowhere, app.Preview, app.Handler, DesignedApp.Token, browser: NoBrowser.Instance));

        var (_, stopped) = await mcp.CallAsync("app_info");
        await mcp.CallAsync("preview_start");
        var (_, running) = await mcp.CallAsync("app_info");
        var (refused, missing) = await lost.CallAsync("app_info");

        Assert.Equal(Path.Combine("Shop", "Shop.csproj"), stopped.GetProperty("project").GetString());
        Assert.Equal(app.App.Root, stopped.GetProperty("folder").GetString());
        Assert.Equal("1.2.3", stopped.GetProperty("version").GetString());
        Assert.Equal("stopped", stopped.GetProperty("processes").GetProperty("web").GetProperty("state").GetString());
        Assert.Equal("stopped", stopped.GetProperty("processes").GetProperty("desktop").GetProperty("state").GetString());
        var web = running.GetProperty("processes").GetProperty("web");
        Assert.Equal(("running", "http://localhost:4100/"), (web.GetProperty("state").GetString(), web.GetProperty("address").GetString()));
        Assert.True(refused.IsError);
        Assert.Equal("app-not-found", missing.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    [Trait("AC", "MCP-03")]
    public async Task ThePreviewStartsAsAiorosDevStartsTheAppAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        var started = new List<(ProcessStartInfo Start, FakeProcess Process)>();
        var launch = PreviewLaunch.Development("/usr/share/dotnet/dotnet", DesignedApp.Token, start =>
        {
            var process = new FakeProcess();
            process.Write("Building...");
            process.Write("      Now listening on: " + start.ArgumentList[^1]["--urls=".Length..]);
            started.Add((start, process));
            return process;
        });
        var log = new StringWriter();
        await using var preview = new WatchPreview(app.App, launch, log);
        await using var mcp = await McpHarness.ServeAsync(app.Tools(preview));

        var (_, first) = await mcp.CallAsync("preview_start");
        var (_, second) = await mcp.CallAsync("preview_start");
        var (_, stop) = await mcp.CallAsync("preview_stop");
        var (_, info) = await mcp.CallAsync("app_info");
        var (_, again) = await mcp.CallAsync("preview_start");

        var (start, process) = started[0];
        var urls = start.ArgumentList[^1];
        Assert.StartsWith("--urls=http://localhost:", urls, StringComparison.Ordinal);
        Assert.Equal(["watch", "--project", Path.Combine("Shop", "Shop.csproj"), "--non-interactive", "--", urls], start.ArgumentList);
        Assert.Equal(("/usr/share/dotnet/dotnet", app.Folder.FullName), (start.FileName, start.WorkingDirectory));
        Assert.Equal("Development", start.Environment["ASPNETCORE_ENVIRONMENT"]);
        Assert.Equal(DesignedApp.Token, start.Environment["Aioros__DevelopmentToken"]);
        Assert.Equal(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture), start.Environment["Aioros__DevelopmentTool"]);
        var address = urls["--urls=".Length..] + "/";
        Assert.Equal(address, first.GetProperty("web").GetProperty("address").GetString());
        Assert.Equal(address, second.GetProperty("web").GetProperty("address").GetString());
        Assert.Contains("Building...", log.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Building...", mcp.Output, StringComparison.Ordinal);
        Assert.Equal(["web"], stop.GetProperty("stopped").EnumerateArray().Select(static name => name.GetString()));
        Assert.True(process.Stopped);
        Assert.Equal("stopped", info.GetProperty("processes").GetProperty("web").GetProperty("state").GetString());
        Assert.Equal(2, started.Count);
        Assert.Equal("running", again.GetProperty("web").GetProperty("state").GetString());
    }

    [Fact]
    [Trait("AC", "MCP-04")]
    public async Task TheToolsThatNeedTheAppStartItAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());
        var broken = new FakePreview(new Uri("http://localhost:4100/"), "Shop/Pages/Page.axaml(3,1): error AVLN2000: Unexpected end of file");
        await using var failing = await McpHarness.ServeAsync(app.Tools(broken));

        var before = app.Preview.Starts;
        var (pushed, _) = await mcp.CallAsync("xaml_push", new() { ["source"] = "Pages/Page.axaml", ["xaml"] = DesignedApp.Page("pushed"), ["frames"] = "none" });
        var (refused, notRunning) = await failing.CallAsync("render_route", new() { ["path"] = "/" });
        var (listed, routes) = await failing.CallAsync("list_routes");

        Assert.Equal((0, 1), (before, app.Preview.Starts));
        Assert.NotEqual(true, pushed.IsError);
        Assert.True(refused.IsError);
        var error = notRunning.GetProperty("error");
        Assert.Equal("not-running", error.GetProperty("code").GetString());
        Assert.Contains("AVLN2000", error.GetProperty("output").GetString(), StringComparison.Ordinal);
        Assert.True(listed.IsError);
        Assert.Equal("not-running", routes.GetProperty("error").GetProperty("code").GetString());
    }

    private sealed class FakeProcess : IAppProcess
    {
        private readonly Channel<string> _lines = Channel.CreateUnbounded<string>();

        private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ChannelReader<string> Lines => _lines.Reader;

        public Task Exited => _exited.Task;

        public bool Stopped { get; private set; }

        public void Write(string line) => _lines.Writer.TryWrite(line);

        public void Stop()
        {
            Stopped = true;
            _lines.Writer.TryComplete();
            _exited.TrySetResult();
        }

        public ValueTask DisposeAsync()
        {
            Stop();
            return ValueTask.CompletedTask;
        }
    }
}
