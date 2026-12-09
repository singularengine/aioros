using System.Text.Json.Nodes;
using Aioros.Mcp;

namespace Aioros.Cli.Tests.Mcp;

public sealed class HubTests
{
    private static async Task WriteHubAsync(DesignedApp app, string file, string token)
    {
        Directory.CreateDirectory(Path.Combine(app.Folder.FullName, ".aioros"));
        var hub = new JsonObject { ["address"] = "http://localhost:4200", ["mcp"] = "/mcp", ["token"] = token };
        await File.WriteAllTextAsync(Path.Combine(app.Folder.FullName, file), hub.ToJsonString(), TestContext.Current.CancellationToken);
    }

    private static Task<McpHarness> StartAsync(DesignedApp app, FakeHub hub, string? command, string name = "billing", TextWriter? log = null) =>
        McpHarness.StartAsync(harness => McpServe.RunAsync(new McpHost(app.App, name, command, hub.Handler, app.Tools(), log), harness.ServerInput, harness.ServerOutput, TestContext.Current.CancellationToken));

    private static async Task<List<string>> ToolsAsync(McpHarness mcp) =>
        [.. (await mcp.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken)).Select(static tool => tool.Name)];

    [Fact]
    [Trait("AC", "MCP-19")]
    public async Task AHubThatAnswersIsBridgedAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync();
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken);
        await using var mcp = await StartAsync(app, hub, null);

        var tools = await ToolsAsync(mcp);
        var (_, echo) = await mcp.CallAsync("hub_echo", new() { ["text"] = "hi" });
        await mcp.EndAsync();

        Assert.Contains("hub_echo", tools);
        Assert.DoesNotContain("app_info", tools);
        Assert.Equal("hub: hi", echo.GetProperty("echo").GetString());
        var calls = hub.Calls.ToList();
        Assert.Equal(["session_open", "hub_echo", "session_close"], calls.Select(static call => call.Tool));
        Assert.Equal([FakeHub.HubToken, FakeHub.SessionToken, FakeHub.HubToken], calls.Select(static call => call.Bearer));
        Assert.Equal("billing", calls[0].Arguments!["name"]!.GetValue<string>());
        Assert.Equal("billing-1", calls[2].Arguments!["name"]!.GetValue<string>());
    }

    [Fact]
    [Trait("AC", "MCP-20")]
    public async Task AHubThatDoesNotAnswerIsStartedOrTheToolsAreServedAloneAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync();
        await WriteHubAsync(app, ".aioros/hub.json", "stale-token");
        await WriteHubAsync(app, "hub.next.json", FakeHub.HubToken);

        List<string> started, alone, unstarted;
        await using (var mcp = await StartAsync(app, hub, "cp hub.next.json .aioros/hub.json"))
        {
            started = await ToolsAsync(mcp);
        }

        File.Delete(Path.Combine(app.Folder.FullName, ".aioros", "hub.json"));
        await using (var mcp = await StartAsync(app, hub, null))
        {
            alone = await ToolsAsync(mcp);
        }

        await using (var mcp = await StartAsync(app, hub, "true"))
        {
            unstarted = await ToolsAsync(mcp);
        }

        Assert.Contains("hub_echo", started);
        Assert.Equal("session_open", hub.Calls.First().Tool);
        Assert.Contains("app_info", alone);
        Assert.DoesNotContain("hub_echo", alone);
        Assert.Contains("app_info", unstarted);
    }

    [Fact]
    [Trait("AC", "MCP-22")]
    public async Task AHubThatRefusesTheSessionIsReportedNeverBypassedAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync();
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken);
        await File.WriteAllTextAsync(Path.Combine(app.Folder.FullName, "started"), "", TestContext.Current.CancellationToken);
        using var log = new StringWriter();
        await using var mcp = await StartAsync(app, hub, "rm started", FakeHub.Refused, log);

        var tools = await ToolsAsync(mcp);
        var (result, answer) = await mcp.CallAsync("hub_refused");

        Assert.Equal(["hub_refused"], tools);
        Assert.True(result.IsError);
        Assert.Equal("session-limit", answer.GetProperty("error").GetProperty("code").GetString());
        Assert.Equal(3, answer.GetProperty("error").GetProperty("limit").GetInt32());
        Assert.True(File.Exists(Path.Combine(app.Folder.FullName, "started")));
        Assert.Contains("session-limit", log.ToString(), StringComparison.Ordinal);
        Assert.Contains("three sessions", log.ToString(), StringComparison.Ordinal);
    }
}
