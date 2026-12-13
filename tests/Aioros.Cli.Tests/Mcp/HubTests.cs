using System.IO.Pipelines;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aioros.Mcp;
using Aioros.Mcp.Hub;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Aioros.Cli.Tests.Mcp;

public sealed class HubTests
{
    private static async Task WriteHubAsync(DesignedApp app, string file, string token, string address = "http://localhost:4200", string mcp = "/mcp")
    {
        Directory.CreateDirectory(Path.Combine(app.Folder.FullName, ".aioros"));
        var hub = new JsonObject { ["address"] = address, ["mcp"] = mcp, ["token"] = token };
        await File.WriteAllTextAsync(Path.Combine(app.Folder.FullName, file), hub.ToJsonString(), TestContext.Current.CancellationToken);
    }

    private static Task<McpHarness> StartAsync(DesignedApp app, FakeHub hub, string? command, string name = "billing", TextWriter? log = null, TimeProvider? time = null, HubUser? user = null, McpClientOptions? options = null, McpApp? on = null) =>
        McpHarness.StartAsync(harness => McpServe.RunAsync(new McpHost(on ?? app.App, name, command, hub.Handler, app.Tools(), log, time, user), harness.ServerInput, harness.ServerOutput, TestContext.Current.CancellationToken), options);

    private static List<(string Request, string Decision)> Answered(FakeHub hub) =>
        [.. hub.Calls.Where(static call => call.Tool == "permission_answer").Select(static call => (call.Arguments!["request"]!.GetValue<string>(), call.Arguments["decision"]!.GetValue<string>()))];

    private static void AssertPermissionRequest(JsonElement answer, string request)
    {
        var error = answer.GetProperty("error");
        Assert.Equal(
            ("permission-required", "Allow billing to take a screenshot on /inbox?", request, "screenshot", "billing", "/inbox"),
            (error.GetProperty("code").GetString(), error.GetProperty("message").GetString(), error.GetProperty("request").GetString(), error.GetProperty("capability").GetString(), error.GetProperty("session").GetString(), error.GetProperty("route").GetString()));
    }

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
        var calls = hub.Calls.Where(static call => call.Tool != "session_alive").ToList();
        Assert.Equal(["session_open", "hub_echo", "session_close"], calls.Select(static call => call.Tool));
        Assert.Equal([FakeHub.HubToken, FakeHub.SessionToken, FakeHub.HubToken], calls.Select(static call => call.Bearer));
        Assert.Equal("billing", calls[0].Arguments!["name"]!.GetValue<string>());
        Assert.Equal("billing-1", calls[2].Arguments!["name"]!.GetValue<string>());
    }

    [Fact]
    [Trait("AC", "MCP-47")]
    public async Task AHubFileNamingAnAddressOffTheLoopbackIsNotBridgedAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync();
        var log = new StringWriter();

        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken, address: "http://hub.example:4200");
        List<string> remote;
        await using (var mcp = await StartAsync(app, hub, null, log: log))
        {
            remote = await ToolsAsync(mcp);
        }

        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken, mcp: "http://hub.example/mcp");
        List<string> elsewhere;
        await using (var mcp = await StartAsync(app, hub, null, log: log))
        {
            elsewhere = await ToolsAsync(mcp);
        }

        var unbridged = hub.Calls.Count;
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken, address: "http://127.0.0.1:4200");
        List<string> loopback;
        await using (var mcp = await StartAsync(app, hub, null))
        {
            loopback = await ToolsAsync(mcp);
        }

        Assert.Equal(0, unbridged);
        Assert.Contains("app_info", remote);
        Assert.Contains("app_info", elsewhere);
        Assert.DoesNotContain("hub_echo", remote);
        Assert.DoesNotContain("hub_echo", elsewhere);
        Assert.Contains("hub_echo", loopback);
        var lines = log.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Count(static line => line.Contains("not a loopback address", StringComparison.Ordinal)));
        Assert.Contains(lines, static line => line.Contains("http://hub.example:4200/", StringComparison.Ordinal));
        Assert.Contains(lines, static line => line.Contains("http://hub.example/mcp", StringComparison.Ordinal));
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

    [Fact]
    [Trait("AC", "MCP-60")]
    public async Task AStartedHubIsToldTheAppsProjectAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync();
        await WriteHubAsync(app, "hub.next.json", FakeHub.HubToken);
        var told = Path.Combine(app.Folder.FullName, "told");
        await File.WriteAllTextAsync(Path.Combine(app.Folder.FullName, "hub.sh"), "echo \"$@:${AIOROS_PROJECT-unset}\" > told\ncp hub.next.json .aioros/hub.json\n", TestContext.Current.CancellationToken);

        await using (var mcp = await StartAsync(app, hub, "sh hub.sh first"))
        {
            await ToolsAsync(mcp);
        }

        var project = await File.ReadAllTextAsync(told, TestContext.Current.CancellationToken);
        File.Delete(Path.Combine(app.Folder.FullName, ".aioros", "hub.json"));
        Environment.SetEnvironmentVariable(McpServe.ProjectVariable, "inherited");
        try
        {
            await using var mcp = await StartAsync(app, hub, "sh hub.sh first", on: app.App with { Project = null });
            await ToolsAsync(mcp);
        }
        finally
        {
            Environment.SetEnvironmentVariable(McpServe.ProjectVariable, null);
        }

        Assert.Equal($"first:{Path.Combine(app.Folder.FullName, "Shop", "Shop.csproj")}", project.Trim());
        Assert.Equal("first:unset", (await File.ReadAllTextAsync(told, TestContext.Current.CancellationToken)).Trim());
    }

    [Fact]
    [Trait("AC", "MCP-61")]
    public async Task AnAmbiguousAppIsRefusedWithItsCandidatesAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync();
        string[] candidates = [Path.Combine("Admin", "Admin.csproj"), Path.Combine("Shop", "Shop.csproj")];
        var ambiguous = new McpApp(app.Folder.FullName, null, "1.2.3") { Candidates = [.. candidates] };
        using var log = new StringWriter();
        List<string> started, alone;
        CallToolResult result;
        JsonElement answer;
        await using (var mcp = await StartAsync(app, hub, "touch started", log: log, on: ambiguous))
        {
            started = await ToolsAsync(mcp);
            (result, answer) = await mcp.CallAsync("app_ambiguous");
        }

        await using (var mcp = await StartAsync(app, hub, null, on: ambiguous))
        {
            alone = await ToolsAsync(mcp);
        }

        var error = answer.GetProperty("error");
        Assert.Equal(["app_ambiguous"], started);
        Assert.Equal(["app_ambiguous"], alone);
        Assert.False(File.Exists(Path.Combine(app.Folder.FullName, "started")));
        Assert.True(result.IsError);
        Assert.Equal("app-ambiguous", error.GetProperty("code").GetString());
        Assert.Equal(candidates, error.GetProperty("candidates").EnumerateArray().Select(static candidate => candidate.GetString()!));
        Assert.All([.. candidates, "--project"], word => Assert.Contains(word, error.GetProperty("message").GetString(), StringComparison.Ordinal));
        Assert.Contains(error.GetProperty("message").GetString()!, log.ToString(), StringComparison.Ordinal);
        Assert.Empty(hub.Calls);
    }

    [Fact]
    [Trait("AC", "MCP-42")]
    public async Task TheBridgeKeepsItsSessionAliveOnAHubThatSupportsItAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync(alive: true);
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken);
        var time = new FakeTimeProvider();
        await using var mcp = await StartAsync(app, hub, null, time: time);

        await hub.State.CalledAsync("session_alive", 1);
        time.Advance(TimeSpan.FromSeconds(29));
        var (_, echo) = await mcp.CallAsync("hub_echo", new() { ["text"] = "hi" });
        var beforeInterval = hub.Calls.Count(static call => call.Tool == "session_alive");
        time.Advance(TimeSpan.FromSeconds(1));
        await hub.State.CalledAsync("session_alive", 2);

        Assert.Equal("hub: hi", echo.GetProperty("echo").GetString());
        Assert.Equal(1, beforeInterval);
        var alive = hub.Calls.Where(static call => call.Tool == "session_alive").ToList();
        Assert.All(alive, static call => Assert.Equal((FakeHub.SessionToken, 30), (call.Bearer, call.Arguments!["every"]!.GetValue<int>())));
        Assert.Equal("session_open", hub.Calls.First().Tool);
    }

    [Fact]
    [Trait("AC", "MCP-43")]
    public async Task AHubWithoutSessionAliveGetsNoKeepAliveAndThatIsNotAnErrorAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync();
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken);
        var time = new FakeTimeProvider();
        using var log = new StringWriter();
        await using var mcp = await StartAsync(app, hub, null, log: log, time: time);

        await mcp.CallAsync("hub_echo", new() { ["text"] = "one" });
        time.Advance(TimeSpan.FromSeconds(30));
        await mcp.CallAsync("hub_echo", new() { ["text"] = "two" });
        time.Advance(TimeSpan.FromSeconds(30));
        var (_, echo) = await mcp.CallAsync("hub_echo", new() { ["text"] = "three" });

        Assert.Equal("hub: three", echo.GetProperty("echo").GetString());
        Assert.DoesNotContain(hub.Calls, static call => call.Tool == "session_alive");
        Assert.Equal(string.Empty, log.ToString());
    }

    [Fact]
    [Trait("AC", "MCP-44")]
    public async Task ASessionTheHubNoLongerAdmitsIsOpenedAgainOnceAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync(alive: true);
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken);
        var time = new FakeTimeProvider();
        await using var mcp = await StartAsync(app, hub, null, time: time);
        await hub.State.CalledAsync("session_alive", 1);

        hub.State.Expire(FakeHub.SessionToken);
        var (_, echo) = await mcp.CallAsync("hub_echo", new() { ["text"] = "again" });
        time.Advance(TimeSpan.FromSeconds(30));
        await hub.State.CalledAsync("session_alive", 2);
        var renewed = hub.Calls.ToList();
        hub.State.AdmitNone = true;
        hub.State.Expire(FakeHub.SessionToken + "-2");
        var refused = await Record.ExceptionAsync(() => mcp.CallAsync("hub_echo", new() { ["text"] = "still" }));
        await mcp.EndAsync();

        Assert.Equal("hub: again", echo.GetProperty("echo").GetString());
        Assert.Equal([FakeHub.HubToken, FakeHub.HubToken], renewed.Where(static call => call.Tool == "session_open").Select(static call => call.Bearer));
        Assert.Equal(FakeHub.SessionToken + "-2", renewed.Single(static call => call.Tool == "hub_echo").Bearer);
        Assert.Equal(FakeHub.SessionToken + "-2", renewed.Last(static call => call.Tool == "session_alive").Bearer);
        Assert.NotNull(refused);
        Assert.Equal(3, hub.Calls.Count(static call => call.Tool == "session_open"));
        Assert.Equal("session_close", hub.Calls.Last().Tool);
    }

    [Fact]
    [Trait("AC", "MCP-45")]
    public async Task ASessionThatCannotBeOpenedAgainEndsTheBridgeLoudlyAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync(alive: true);
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken);
        using var log = new StringWriter();
        await using var mcp = await StartAsync(app, hub, "touch started", log: log, time: new FakeTimeProvider());
        await hub.State.CalledAsync("session_alive", 1);

        hub.State.RefuseNew = true;
        hub.State.Expire(FakeHub.SessionToken);
        var refused = await Record.ExceptionAsync(() => mcp.CallAsync("hub_echo", new() { ["text"] = "again" }));
        await mcp.Server;

        Assert.NotNull(refused);
        Assert.Contains("session-limit", log.ToString(), StringComparison.Ordinal);
        Assert.Contains("three sessions", log.ToString(), StringComparison.Ordinal);
        Assert.Equal(2, hub.Calls.Count(static call => call.Tool == "session_open"));
        Assert.DoesNotContain(hub.Calls, static call => call.Tool == "hub_echo");
        Assert.False(File.Exists(Path.Combine(app.Folder.FullName, "started")));
    }

    [Fact]
    [Trait("AC", "MCP-46")]
    public async Task TheBridgeOpensItsSessionAsTheDesignUserAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken);
        await using var hub = await FakeHub.StartAsync(user: true);
        await using (var mcp = await StartAsync(app, hub, null, user: HubUser.Of("ada", "editor,billing")))
        {
            await mcp.CallAsync("hub_echo", new() { ["text"] = "hi" });
            hub.State.Expire(FakeHub.SessionToken);
            await mcp.CallAsync("hub_echo", new() { ["text"] = "again" });
            await mcp.EndAsync();
        }

        foreach (var user in (HubUser?[])[HubUser.Of(null, "editor"), HubUser.Of(null, null)])
        {
            await using var mcp = await StartAsync(app, hub, null, user: user);
            await mcp.CallAsync("hub_echo", new() { ["text"] = "hi" });
            await mcp.EndAsync();
        }

        await using var plain = await FakeHub.StartAsync();
        await using var other = await StartAsync(app, plain, null, user: HubUser.Of("ada", "editor,billing"));
        var (_, echo) = await other.CallAsync("hub_echo", new() { ["text"] = "hi" });

        Assert.Equal(
            [("ada", "editor,billing"), ("ada", "editor,billing"), ("designer", "editor"), (null, null)],
            hub.Calls.Where(static call => call.Tool == "session_open").Select(static call => Opened(call.Arguments)));
        Assert.Equal("hub: hi", echo.GetProperty("echo").GetString());
        Assert.Equal(("ada", "editor,billing"), Opened(plain.Calls.Single(static call => call.Tool == "session_open").Arguments));
    }

    [Fact]
    [Trait("AC", "MCP-49")]
    public async Task AHandshakeTheAgentStartsAgainAfterAProbeIsRelayedWithItsOwnVersionAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync();
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken);
        var toServer = new Pipe();
        var toAgent = new Pipe();
        var server = Task.Run(() => McpServe.RunAsync(new McpHost(app.App, "billing", null, hub.Handler, app.Tools()), toServer.Reader.AsStream(), toAgent.Writer.AsStream(), TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);
        await using var agent = new AgentLine(toServer.Writer, toAgent.Reader);

        var discover = await agent.AskAsync(1, "server/discover", new JsonObject { ["_meta"] = new JsonObject { ["io.modelcontextprotocol/protocolVersion"] = "2026-07-28", ["io.modelcontextprotocol/clientCapabilities"] = new JsonObject() } });
        var initialize = await agent.AskAsync(2, "initialize", new JsonObject { ["protocolVersion"] = "2025-11-25", ["capabilities"] = new JsonObject(), ["clientInfo"] = new JsonObject { ["name"] = "agent", ["version"] = "1.0" } });
        await agent.TellAsync("notifications/initialized");
        var tools = await agent.AskAsync(3, "tools/list", []);
        await toServer.Writer.CompleteAsync();
        await server;

        Assert.NotNull(discover["result"]);
        Assert.Equal("2025-11-25", initialize["result"]?["protocolVersion"]?.GetValue<string>());
        Assert.Contains(tools["result"]!["tools"]!.AsArray(), static tool => tool!["name"]!.GetValue<string>() == "hub_echo");
        var handshake = hub.State.Requests.SkipWhile(static request => request.Method != "initialize").ToList();
        Assert.Equal(("initialize", "2025-11-25", "2025-11-25"), handshake[0]);
        Assert.Equal("2025-11-25", handshake.First(static request => request.Method == "tools/list").Header);
    }

    [Fact]
    [Trait("AC", "MCP-50")]
    public async Task AHandshakeWhoseVersionIsNotAProtocolVersionIsRelayedWithoutOneAsync()
    {
        const string Forged = "2025-11-25\r\nX-Injected: yes";
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync();
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken);
        var toServer = new Pipe();
        var toAgent = new Pipe();
        var server = Task.Run(() => McpServe.RunAsync(new McpHost(app.App, "billing", null, hub.Handler, app.Tools()), toServer.Reader.AsStream(), toAgent.Writer.AsStream(), TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);
        await using var agent = new AgentLine(toServer.Writer, toAgent.Reader);

        await agent.AskAsync(1, "initialize", new JsonObject { ["protocolVersion"] = Forged, ["capabilities"] = new JsonObject(), ["clientInfo"] = new JsonObject { ["name"] = "agent", ["version"] = "1.0" } });
        await toServer.Writer.CompleteAsync();
        await server;

        var handshake = hub.State.Requests.Single(static request => request.Method == "initialize");
        Assert.Equal(("initialize", string.Empty, Forged), handshake);
        Assert.DoesNotContain(hub.State.Requests, static request => request.Header.Contains("X-Injected", StringComparison.Ordinal));
    }

    private sealed class AgentLine(PipeWriter toServer, PipeReader fromServer) : IAsyncDisposable
    {
        private readonly StreamWriter _writer = new(toServer.AsStream()) { AutoFlush = true };

        private readonly StreamReader _reader = new(fromServer.AsStream());

        public async Task<JsonObject> AskAsync(int id, string method, JsonObject parameters)
        {
            await _writer.WriteLineAsync(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters }.ToJsonString());
            while (await _reader.ReadLineAsync(TestContext.Current.CancellationToken) is { } line)
            {
                if (JsonNode.Parse(line) is JsonObject answer && answer["id"]?.GetValue<int>() == id)
                {
                    return answer;
                }
            }

            throw new InvalidOperationException("The bridge ended before it answered " + method + ".");
        }

        public Task TellAsync(string method) => _writer.WriteLineAsync(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = method }.ToJsonString());

        public async ValueTask DisposeAsync()
        {
            _reader.Dispose();
            await _writer.DisposeAsync();
        }
    }

    private static (string? User, string? Roles) Opened(JsonObject? arguments) =>
        (arguments?["user"]?.GetValue<string>(), arguments?["roles"] is JsonArray roles ? string.Join(",", roles.Select(static role => role!.GetValue<string>())) : null);

    [Fact]
    [Trait("AC", "MCP-52")]
    public async Task AHubsPermissionRequestIsAskedOfAnAgentThatCanBeAskedAndTheCallSentAgainWhenAllowedAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync();
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken);
        var agent = new PromptedAgent("once", "session");
        await using var mcp = await StartAsync(app, hub, null, options: agent.Options);

        var (first, once) = await mcp.CallAsync("hub_guarded", new() { ["text"] = "one" });
        var (_, session) = await mcp.CallAsync("hub_guarded", new() { ["text"] = "two" });
        await mcp.EndAsync();

        Assert.NotEqual(true, first.IsError);
        Assert.Equal("hub: one", once.GetProperty("guarded").GetString());
        Assert.Equal("hub: two", session.GetProperty("guarded").GetString());
        Assert.Equal(2, agent.Asked.Count);
        var prompt = agent.Asked.First();
        Assert.Equal("Allow billing to take a screenshot on /inbox?\n\nCapability: screenshot\nSession: billing\nRoute: /inbox", prompt["message"]!.GetValue<string>());
        var schema = prompt["requestedSchema"]!;
        var decision = schema["properties"]!["decision"]!;
        Assert.Equal(["decision"], schema["required"]!.AsArray().Select(static name => name!.GetValue<string>()));
        Assert.Equal("string", decision["type"]!.GetValue<string>());
        Assert.Equal(["once", "session", "deny"], decision["enum"]!.AsArray().Select(static value => value!.GetValue<string>()));
        Assert.Equal(["Allow once", "Always this session", "Deny"], decision["enumNames"]!.AsArray().Select(static value => value!.GetValue<string>()));
        Assert.Equal([("r-1", "once"), ("r-2", "session")], Answered(hub));
        var guarded = hub.Calls.Where(static call => call.Tool is "hub_guarded" or "permission_answer").ToList();
        Assert.Equal(["hub_guarded", "permission_answer", "hub_guarded", "hub_guarded", "permission_answer", "hub_guarded"], guarded.Select(static call => call.Tool));
        Assert.All(guarded, static call => Assert.Equal(FakeHub.SessionToken, call.Bearer));
    }

    [Fact]
    [Trait("AC", "MCP-53")]
    public async Task APermissionRequestTheAgentCannotOrDoesNotAnswerIsRelayedUnchangedAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken);

        await using var plainHub = await FakeHub.StartAsync();
        await using (var plain = await StartAsync(app, plainHub, null))
        {
            var (refused, answer) = await plain.CallAsync("hub_guarded", new() { ["text"] = "one" });
            await plain.EndAsync();
            Assert.True(refused.IsError);
            AssertPermissionRequest(answer, "r-1");
            Assert.DoesNotContain("elicitation/create", plain.Output, StringComparison.Ordinal);
            Assert.Empty(Answered(plainHub));
            Assert.Single(plainHub.Calls, static call => call.Tool == "hub_guarded");
        }

        await using var refusingHub = await FakeHub.StartAsync();
        var refusing = new PromptedAgent("decline", "cancel", "deny");
        await using (var mcp = await StartAsync(app, refusingHub, null, options: refusing.Options))
        {
            var (_, declined) = await mcp.CallAsync("hub_guarded", new() { ["text"] = "one" });
            var (_, cancelled) = await mcp.CallAsync("hub_guarded", new() { ["text"] = "two" });
            var (_, denied) = await mcp.CallAsync("hub_guarded", new() { ["text"] = "three" });
            await mcp.EndAsync();
            AssertPermissionRequest(declined, "r-1");
            AssertPermissionRequest(cancelled, "r-2");
            AssertPermissionRequest(denied, "r-3");
            Assert.Equal(3, refusing.Asked.Count);
            Assert.Equal([("r-3", "deny")], Answered(refusingHub));
            Assert.Equal(3, refusingHub.Calls.Count(static call => call.Tool == "hub_guarded"));
        }

        await using var stubbornHub = await FakeHub.StartAsync();
        stubbornHub.State.IgnoreGrants = true;
        var allowing = new PromptedAgent("once", "once");
        await using (var mcp = await StartAsync(app, stubbornHub, null, options: allowing.Options))
        {
            var (_, still) = await mcp.CallAsync("hub_guarded", new() { ["text"] = "one" });
            await mcp.EndAsync();
            AssertPermissionRequest(still, "r-2");
            Assert.Single(allowing.Asked);
            Assert.Equal([("r-1", "once")], Answered(stubbornHub));
            Assert.Equal(2, stubbornHub.Calls.Count(static call => call.Tool == "hub_guarded"));
        }
    }

    [Fact]
    [Trait("AC", "MCP-54")]
    public async Task TheAgentCannotAnswerAPermissionRequestItselfAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var hub = await FakeHub.StartAsync();
        await WriteHubAsync(app, ".aioros/hub.json", FakeHub.HubToken);
        await using var mcp = await StartAsync(app, hub, null);

        var tools = await ToolsAsync(mcp);
        var early = await Assert.ThrowsAsync<McpProtocolException>(() => mcp.CallAsync("permission_answer", new() { ["request"] = "r-1", ["decision"] = "session" }));
        var (first, refused) = await mcp.CallAsync("hub_guarded", new() { ["text"] = "one" });
        var late = await Assert.ThrowsAsync<McpProtocolException>(() => mcp.CallAsync("permission_answer", new() { ["request"] = "r-1", ["decision"] = "session" }));
        var (second, still) = await mcp.CallAsync("hub_guarded", new() { ["text"] = "two" });
        await mcp.EndAsync();

        Assert.Contains("hub_guarded", tools);
        Assert.DoesNotContain("permission_answer", tools);
        Assert.Equal((McpErrorCode.InvalidParams, McpErrorCode.InvalidParams), (early.ErrorCode, late.ErrorCode));
        Assert.Contains("permission_answer", late.Message, StringComparison.Ordinal);
        Assert.True(first.IsError);
        Assert.True(second.IsError);
        AssertPermissionRequest(refused, "r-1");
        AssertPermissionRequest(still, "r-2");
        Assert.Empty(Answered(hub));
    }
}
