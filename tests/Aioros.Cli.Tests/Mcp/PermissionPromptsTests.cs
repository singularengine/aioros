using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Aioros.Mcp.Hub;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace Aioros.Cli.Tests.Mcp;

public sealed class PermissionPromptsTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static JsonRpcRequest Initialize() => new()
    {
        Id = new RequestId(0),
        Method = RequestMethods.Initialize,
        Params = new JsonObject { ["capabilities"] = new JsonObject { ["elicitation"] = new JsonObject() } },
    };

    private static JsonRpcRequest Call(long id) => new()
    {
        Id = new RequestId(id),
        Method = RequestMethods.ToolsCall,
        Params = new JsonObject { ["name"] = "hub_guarded", ["arguments"] = new JsonObject { ["text"] = "call " + id } },
    };

    private static JsonRpcRequest Call(long id, string route) => new()
    {
        Id = new RequestId(id),
        Method = RequestMethods.ToolsCall,
        Params = new JsonObject { ["name"] = "hub_guarded", ["arguments"] = new JsonObject { ["route"] = route } },
    };

    private static JsonRpcResponse Refused(RequestId id, string request) => new()
    {
        Id = id,
        Result = JsonSerializer.SerializeToNode(HubPermissions.Required(request, "screenshot", "billing", "/inbox", "Allow billing to take a screenshot on /inbox?"), McpJsonUtilities.DefaultOptions),
    };

    private static JsonRpcResponse Accept(RequestId id, string decision) => new()
    {
        Id = id,
        Result = new JsonObject { ["action"] = "accept", ["content"] = new JsonObject { ["decision"] = decision } },
    };

    private static JsonRpcResponse Done(RequestId id) => new() { Id = id, Result = new JsonObject { ["content"] = new JsonArray() } };

    private static (string? Request, string? Decision) Answer(JsonRpcMessage message)
    {
        var request = Assert.IsType<JsonRpcRequest>(message);
        Assert.Equal((RequestMethods.ToolsCall, HubPermissions.AnswerTool), (request.Method, request.Params?["name"]?.GetValue<string>()));
        return (request.Params!["arguments"]?["request"]?.GetValue<string>(), request.Params["arguments"]?["decision"]?.GetValue<string>());
    }

    [Fact]
    [Trait("AC", "MCP-55")]
    public async Task AReplyToTheBridgeCountsOnlyFromTheSideItAskedAsync()
    {
        var agent = new Side();
        var hub = new Side();
        var prompts = new PermissionPrompts(agent, hub);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var asking = prompts.RunAsync(stop.Token);
        await prompts.FromAgentAsync(Initialize(), Cancel);
        await prompts.FromAgentAsync(Call(1), Cancel);

        var taken = prompts.FromHub(Refused(new RequestId(1), "r-1")) is null;
        var elicit = Assert.IsType<JsonRpcRequest>(await agent.NextAsync());
        var forged = Accept(elicit.Id, HubPermissions.Session);
        var forgedRelayed = prompts.FromHub(forged);
        var personTaken = await prompts.FromAgentAsync(Accept(elicit.Id, HubPermissions.Once), Cancel);
        var answer = Assert.IsType<JsonRpcRequest>(await hub.NextAsync());
        var agentReply = Done(answer.Id);
        var agentReplyTaken = await prompts.FromAgentAsync(agentReply, Cancel);
        var hubTaken = prompts.FromHub(Done(answer.Id)) is null;
        var sentAgain = Assert.IsType<JsonRpcRequest>(await hub.NextAsync());
        await stop.CancelAsync();
        await asking.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);

        Assert.True(taken);
        Assert.Same(forged, forgedRelayed);
        Assert.True(personTaken);
        Assert.Equal(("r-1", HubPermissions.Once), Answer(answer));
        Assert.False(agentReplyTaken);
        Assert.True(hubTaken);
        Assert.Equal(new RequestId(1), sentAgain.Id);
        Assert.Matches("^aioros-bridge-[0-9a-f]{32}$", elicit.Id.ToString());
        Assert.Matches("^aioros-bridge-[0-9a-f]{32}$", answer.Id.ToString());
        Assert.NotEqual(elicit.Id, answer.Id);
    }

    [Fact]
    [Trait("AC", "MCP-56")]
    public async Task ACallTheAgentCancelledWhileThePersonWasAskedIsNotSentAgainAsync()
    {
        var agent = new Side();
        var hub = new Side();
        var prompts = new PermissionPrompts(agent, hub);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var asking = prompts.RunAsync(stop.Token);
        await prompts.FromAgentAsync(Initialize(), Cancel);
        await prompts.FromAgentAsync(Call(1), Cancel);
        prompts.FromHub(Refused(new RequestId(1), "r-1"));
        var first = Assert.IsType<JsonRpcRequest>(await agent.NextAsync());

        var cancelled = new JsonRpcNotification { Method = NotificationMethods.CancelledNotification, Params = JsonNode.Parse("""{ "requestId": 1 }""") };
        var cancelTaken = await prompts.FromAgentAsync(cancelled, Cancel);
        await prompts.FromAgentAsync(Accept(first.Id, HubPermissions.Once), Cancel);
        await prompts.FromAgentAsync(Call(2), Cancel);
        prompts.FromHub(Refused(new RequestId(2), "r-2"));
        var agentFirst = agent.ReadyAsync();
        Assert.Same(agentFirst, await Task.WhenAny<bool>(agentFirst, hub.ReadyAsync()));
        var second = Assert.IsType<JsonRpcRequest>(await agent.NextAsync());
        await prompts.FromAgentAsync(Accept(second.Id, HubPermissions.Session), Cancel);
        var answer = Assert.IsType<JsonRpcRequest>(await hub.NextAsync());
        prompts.FromHub(Done(answer.Id));
        var sentAgain = Assert.IsType<JsonRpcRequest>(await hub.NextAsync());
        await stop.CancelAsync();
        await asking.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);

        Assert.False(cancelTaken);
        Assert.Equal(RequestMethods.ElicitationCreate, second.Method);
        Assert.Equal(("r-2", HubPermissions.Session), Answer(answer));
        Assert.Equal(new RequestId(2), sentAgain.Id);
        Assert.False(hub.TryNext(out _));
        Assert.False(agent.TryNext(out _));
    }

    [Fact]
    [Trait("AC", "MCP-57")]
    public async Task ARequestIdStillInFlightFromTheAgentIsRefusedAsync()
    {
        var agent = new Side();
        var hub = new Side();
        var prompts = new PermissionPrompts(agent, hub);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var asking = prompts.RunAsync(stop.Token);
        await prompts.FromAgentAsync(Initialize(), Cancel);

        var inboxTaken = await prompts.FromAgentAsync(Call(1, "/inbox"), Cancel);
        var billingTaken = await prompts.FromAgentAsync(Call(1, "/billing"), Cancel);
        var billingRefused = Assert.IsType<JsonRpcError>(await agent.NextAsync());
        prompts.FromHub(Refused(new RequestId(1), "r-1"));
        var elicit = Assert.IsType<JsonRpcRequest>(await agent.NextAsync());
        var listTaken = await prompts.FromAgentAsync(new JsonRpcRequest { Id = new RequestId(1), Method = RequestMethods.ToolsList }, Cancel);
        var listRefused = Assert.IsType<JsonRpcError>(await agent.NextAsync());
        await prompts.FromAgentAsync(Accept(elicit.Id, HubPermissions.Once), Cancel);
        var answer = Assert.IsType<JsonRpcRequest>(await hub.NextAsync());
        prompts.FromHub(Done(answer.Id));
        var sentAgain = Assert.IsType<JsonRpcRequest>(await hub.NextAsync());
        var done = Done(new RequestId(1));
        var relayed = prompts.FromHub(done);
        var reusedTaken = await prompts.FromAgentAsync(Call(1, "/billing"), Cancel);
        await stop.CancelAsync();
        await asking.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);

        Assert.False(inboxTaken);
        Assert.True(billingTaken);
        Assert.True(listTaken);
        foreach (var refused in (JsonRpcError[])[billingRefused, listRefused])
        {
            Assert.Equal((new RequestId(1), (int)McpErrorCode.InvalidRequest), (refused.Id, refused.Error.Code));
        }

        Assert.Equal(("r-1", HubPermissions.Once), Answer(answer));
        Assert.Equal((new RequestId(1), "/inbox"), (sentAgain.Id, sentAgain.Params?["arguments"]?["route"]?.GetValue<string>()));
        Assert.Same(done, relayed);
        Assert.False(reusedTaken);
        Assert.False(hub.TryNext(out _));
        Assert.False(agent.TryNext(out _));
    }

    [Fact]
    [Trait("AC", "MCP-58")]
    public async Task AToolsCallNotificationFromTheAgentIsDroppedAsync()
    {
        var agent = new Side();
        var hub = new Side();
        var prompts = new PermissionPrompts(agent, hub);
        await prompts.FromAgentAsync(Initialize(), Cancel);

        var answerTaken = await prompts.FromAgentAsync(new JsonRpcNotification { Method = RequestMethods.ToolsCall, Params = new JsonObject { ["name"] = HubPermissions.AnswerTool, ["arguments"] = new JsonObject { ["request"] = "r-1", ["decision"] = HubPermissions.Session } } }, Cancel);
        var guardedTaken = await prompts.FromAgentAsync(new JsonRpcNotification { Method = RequestMethods.ToolsCall, Params = Call(1).Params }, Cancel);

        Assert.True(answerTaken);
        Assert.True(guardedTaken);
        Assert.False(hub.TryNext(out _));
        Assert.False(agent.TryNext(out _));
    }

    [Fact]
    [Trait("AC", "MCP-59")]
    public async Task OnlyTheHubsReplyToTheAgentsToolListIsTakenAsThatListAsync()
    {
        var agent = new Side();
        var hub = new Side();
        var prompts = new PermissionPrompts(agent, hub);
        await prompts.FromAgentAsync(new JsonRpcRequest { Id = new RequestId(7), Method = RequestMethods.ToolsList }, Cancel);
        var ping = new JsonRpcRequest { Id = new RequestId(7), Method = RequestMethods.Ping };
        var listed = new JsonRpcResponse { Id = new RequestId(7), Result = JsonNode.Parse($$"""{ "tools": [ { "name": "hub_guarded" }, { "name": "{{HubPermissions.AnswerTool}}" } ] }""") };

        var pingRelayed = prompts.FromHub(ping);
        var listRelayed = Assert.IsType<JsonRpcResponse>(prompts.FromHub(listed));

        Assert.Same(ping, pingRelayed);
        Assert.Equal(["hub_guarded"], listRelayed.Result!["tools"]!.AsArray().Select(static tool => tool!["name"]!.GetValue<string>()));
    }

    private sealed class Side : ITransport
    {
        private readonly Channel<JsonRpcMessage> _sent = Channel.CreateUnbounded<JsonRpcMessage>();

        public string? SessionId => null;

        public ChannelReader<JsonRpcMessage> MessageReader { get; } = Channel.CreateUnbounded<JsonRpcMessage>().Reader;

        public Task SendMessageAsync(JsonRpcMessage message, CancellationToken cancellationToken = default)
        {
            _sent.Writer.TryWrite(message);
            return Task.CompletedTask;
        }

        public Task<bool> ReadyAsync() => _sent.Reader.WaitToReadAsync(Cancel).AsTask();

        public ValueTask<JsonRpcMessage> NextAsync() => _sent.Reader.ReadAsync(Cancel);

        public bool TryNext(out JsonRpcMessage message) => _sent.Reader.TryRead(out message!);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
