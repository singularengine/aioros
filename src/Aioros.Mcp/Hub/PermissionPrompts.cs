using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace Aioros.Mcp.Hub;

/// <summary>
/// The bridge's side of <see cref="HubPermissions"/>: it keeps the agent's tool calls while the agent can be asked, takes
/// the hub's permission requests out of the stream, asks them one at a time, and relays each answer. The answer tool is the
/// bridge's alone: the agent never sees it listed and its own calls to it are refused here. A reply to one of the bridge's
/// requests counts only from the side it was sent to, under an id neither side can predict, and a call the agent cancelled
/// while the person was asked is dropped. A request whose id is still in flight from the agent is refused, so the call the
/// bridge sends again is the one the person was asked about.
/// </summary>
internal sealed class PermissionPrompts(ITransport agent, ITransport hub)
{
    private const string Ids = "aioros-bridge-";

    private readonly Channel<(JsonRpcRequest Call, JsonRpcResponse Refused, Permission Permission)> _asked = Channel.CreateUnbounded<(JsonRpcRequest, JsonRpcResponse, Permission)>();

    private ImmutableDictionary<RequestId, JsonRpcRequest> _calls = ImmutableDictionary<RequestId, JsonRpcRequest>.Empty;

    private ImmutableHashSet<RequestId> _asking = [];

    private ImmutableHashSet<RequestId> _cancelled = [];

    private ImmutableHashSet<RequestId> _lists = [];

    private ImmutableHashSet<RequestId> _inFlight = [];

    private ImmutableDictionary<RequestId, TaskCompletionSource<JsonRpcMessage>> _agentReplies = ImmutableDictionary<RequestId, TaskCompletionSource<JsonRpcMessage>>.Empty;

    private ImmutableDictionary<RequestId, TaskCompletionSource<JsonRpcMessage>> _hubReplies = ImmutableDictionary<RequestId, TaskCompletionSource<JsonRpcMessage>>.Empty;

    private int _elicits;

    /// <summary>
    /// Reads a message from the agent; answers whether it goes no further: a reply to the bridge's own request to the
    /// agent, a request whose id is still in flight or a call of the answer tool, which the bridge refuses itself, or a
    /// tool call sent as a notification, which it drops.
    /// </summary>
    public async ValueTask<bool> FromAgentAsync(JsonRpcMessage message, CancellationToken cancellationToken)
    {
        if (message is JsonRpcRequest request && !ImmutableInterlocked.Update(ref _inFlight, static (ids, id) => ids.Add(id), request.Id))
        {
            await agent.SendMessageAsync(InFlight(request.Id), cancellationToken);
            return true;
        }

        switch (message)
        {
            case JsonRpcRequest { Method: RequestMethods.Initialize } initialize:
                Volatile.Write(ref _elicits, Elicits(initialize.Params) ? 1 : 0);
                return false;
            case JsonRpcRequest { Method: RequestMethods.ToolsCall } call when Text(call.Params?["name"]) == HubPermissions.AnswerTool:
                Settle(call.Id);
                await agent.SendMessageAsync(Refusal(call.Id), cancellationToken);
                return true;
            case JsonRpcNotification { Method: RequestMethods.ToolsCall }:
                return true;
            case JsonRpcRequest { Method: RequestMethods.ToolsCall } call when Volatile.Read(ref _elicits) == 1:
                ImmutableInterlocked.Update(ref _calls, static (calls, call) => calls.SetItem(call.Id, call), call);
                return false;
            case JsonRpcRequest { Method: RequestMethods.ToolsList } list:
                ImmutableInterlocked.Update(ref _lists, static (lists, id) => lists.Add(id), list.Id);
                return false;
            case JsonRpcNotification { Method: NotificationMethods.CancelledNotification } cancelled:
                Cancel(cancelled.Params);
                return false;
            default:
                return Reply(ref _agentReplies, message);
        }
    }

    /// <summary>
    /// Reads a message from the hub and answers what goes on to the agent: none for a reply to the bridge's own request to
    /// the hub or a permission request it asks, the hub's tool list without the answer tool, or the message as it came.
    /// </summary>
    public JsonRpcMessage? FromHub(JsonRpcMessage message)
    {
        if (Reply(ref _hubReplies, message))
        {
            return null;
        }

        var relayed = Relayed(message);
        if (relayed is JsonRpcResponse or JsonRpcError && relayed is JsonRpcMessageWithId { Id: var answered })
        {
            Settle(answered);
        }

        return relayed;
    }

    /// <summary>Frees the id of the agent's request once its answer goes on to the agent, or nothing more answers it.</summary>
    public void Settle(RequestId id) => ImmutableInterlocked.Update(ref _inFlight, static (ids, id) => ids.Remove(id), id);

    private JsonRpcMessage? Relayed(JsonRpcMessage message)
    {
        if (message is JsonRpcResponse or JsonRpcError && message is JsonRpcMessageWithId { Id: var id } && ImmutableInterlocked.Update(ref _lists, static (lists, id) => lists.Remove(id), id))
        {
            return message is JsonRpcResponse { Result: JsonObject result } listed ? WithoutAnswerTool(listed, result) : message;
        }

        if (message is JsonRpcError { Id: var failed })
        {
            ImmutableInterlocked.TryRemove(ref _calls, failed, out _);
            return message;
        }

        if (message is not JsonRpcResponse response || !Volatile.Read(ref _calls).TryGetValue(response.Id, out var call) || Requested(response.Result) is not { } permission)
        {
            if (message is JsonRpcResponse answered)
            {
                ImmutableInterlocked.TryRemove(ref _calls, answered.Id, out _);
            }

            return message;
        }

        ImmutableInterlocked.Update(ref _asking, static (asking, id) => asking.Add(id), call.Id);
        if (!ImmutableInterlocked.TryRemove(ref _calls, call.Id, out _))
        {
            ImmutableInterlocked.Update(ref _asking, static (asking, id) => asking.Remove(id), call.Id);
            return message;
        }

        _asked.Writer.TryWrite((call, response, permission));
        return null;
    }

    /// <summary>Asks each permission request in turn until <paramref name="cancellationToken"/> ends the bridge.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await foreach (var (call, refused, permission) in _asked.Reader.ReadAllAsync(cancellationToken))
        {
            try
            {
                await AskAsync(call, refused, permission, cancellationToken);
            }
            finally
            {
                ImmutableInterlocked.Update(ref _asking, static (asking, id) => asking.Remove(id), call.Id);
                ImmutableInterlocked.Update(ref _cancelled, static (cancelled, id) => cancelled.Remove(id), call.Id);
            }
        }
    }

    private async Task AskAsync(JsonRpcRequest call, JsonRpcResponse refused, Permission permission, CancellationToken cancellationToken)
    {
        if (Cancelled(call.Id))
        {
            return;
        }

        var decision = await DecisionAsync(permission, cancellationToken);
        if (Cancelled(call.Id))
        {
            return;
        }

        var allowed = decision is not null && await ReportedAsync(permission.Request, decision, cancellationToken) && decision != HubPermissions.Deny;
        if (Cancelled(call.Id))
        {
            return;
        }

        if (!allowed)
        {
            await RefuseAsync(refused, cancellationToken);
            return;
        }

        try
        {
            await hub.SendMessageAsync(call, cancellationToken);
        }
        catch (Exception failure) when (failure is HttpRequestException or McpException or IOException)
        {
            await RefuseAsync(refused, cancellationToken);
        }
    }

    private async Task RefuseAsync(JsonRpcResponse refused, CancellationToken cancellationToken)
    {
        Settle(refused.Id);
        await agent.SendMessageAsync(refused, cancellationToken);
    }

    private bool Cancelled(RequestId call)
    {
        if (!Volatile.Read(ref _cancelled).Contains(call))
        {
            return false;
        }

        Settle(call);
        return true;
    }

    private void Cancel(JsonNode? parameters)
    {
        RequestId? id = parameters?["requestId"] is not JsonValue value ? null
            : value.TryGetValue<string>(out var text) ? new RequestId(text)
            : value.TryGetValue<long>(out var number) ? new RequestId(number)
            : null;
        if (id is { } cancelled && !ImmutableInterlocked.TryRemove(ref _calls, cancelled, out _) && Volatile.Read(ref _asking).Contains(cancelled))
        {
            ImmutableInterlocked.Update(ref _cancelled, static (set, id) => set.Add(id), cancelled);
        }
    }

    private static JsonRpcError Refusal(RequestId id) => new()
    {
        Id = id,
        Error = new JsonRpcErrorDetail
        {
            Code = (int)McpErrorCode.InvalidParams,
            Message = $"The tool '{HubPermissions.AnswerTool}' belongs to aioros mcp, which reports the person's answer to a permission request itself; an agent cannot call it.",
        },
    };

    private static JsonRpcError InFlight(RequestId id) => new()
    {
        Id = id,
        Error = new JsonRpcErrorDetail
        {
            Code = (int)McpErrorCode.InvalidRequest,
            Message = $"The request id {id} is already in flight: aioros mcp relays one request per id, so each request needs an id of its own.",
        },
    };

    private static JsonRpcResponse WithoutAnswerTool(JsonRpcResponse listed, JsonObject result)
    {
        if (result["tools"] is not JsonArray tools || !tools.Any(static tool => Text(tool?["name"]) == HubPermissions.AnswerTool))
        {
            return listed;
        }

        var kept = (JsonObject)result.DeepClone();
        var keptTools = (JsonArray)kept["tools"]!;
        foreach (var answerTool in keptTools.Where(static tool => Text(tool?["name"]) == HubPermissions.AnswerTool).ToList())
        {
            keptTools.Remove(answerTool);
        }

        return new JsonRpcResponse { Id = listed.Id, Result = kept };
    }

    private static bool Elicits(JsonNode? parameters) =>
        parameters?["capabilities"]?["elicitation"] is JsonObject elicitation && (elicitation.Count == 0 || elicitation.ContainsKey("form"));

    private static Permission? Requested(JsonNode? result) =>
        result?["isError"]?.GetValueKind() == System.Text.Json.JsonValueKind.True
        && result["structuredContent"]?["error"] is JsonObject error
        && Text(error["code"]) == HubPermissions.Code
        && Text(error["request"]) is { } request
        && Text(error["message"]) is { } message
            ? new Permission(request, message, Text(error["capability"]), Text(error["session"]), Text(error["route"]))
            : null;

    private static string? Decision(JsonRpcMessage answer) =>
        answer is JsonRpcResponse { Result: { } result }
        && Text(result["action"]) == "accept"
        && Text(result["content"]?["decision"]) is (HubPermissions.Once or HubPermissions.Session or HubPermissions.Deny) and var decision
            ? decision
            : null;

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static JsonObject Prompt(Permission permission) => new()
    {
        ["message"] = permission.Question,
        ["requestedSchema"] = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["decision"] = new JsonObject
                {
                    ["type"] = "string",
                    ["title"] = "Permission",
                    ["enum"] = new JsonArray(HubPermissions.Once, HubPermissions.Session, HubPermissions.Deny),
                    ["enumNames"] = new JsonArray("Allow once", "Always this session", "Deny"),
                },
            },
            ["required"] = new JsonArray("decision"),
        },
    };

    private async Task<string?> DecisionAsync(Permission permission, CancellationToken cancellationToken)
    {
        try
        {
            return Decision(await RequestAsync(agent, isAgent: true, RequestMethods.ElicitationCreate, Prompt(permission), cancellationToken));
        }
        catch (Exception failure) when (failure is HttpRequestException or McpException or IOException)
        {
            return null;
        }
    }

    private async Task<bool> ReportedAsync(string request, string decision, CancellationToken cancellationToken)
    {
        try
        {
            var answer = new JsonObject { ["name"] = HubPermissions.AnswerTool, ["arguments"] = new JsonObject { ["request"] = request, ["decision"] = decision } };
            var reported = await RequestAsync(hub, isAgent: false, RequestMethods.ToolsCall, answer, cancellationToken);
            return reported is JsonRpcResponse { Result: var result } && result?["isError"]?.GetValueKind() != System.Text.Json.JsonValueKind.True;
        }
        catch (Exception failure) when (failure is HttpRequestException or McpException or IOException)
        {
            return false;
        }
    }

    private async Task<JsonRpcMessage> RequestAsync(ITransport to, bool isAgent, string method, JsonObject parameters, CancellationToken cancellationToken)
    {
        var id = new RequestId(Ids + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)));
        var reply = new TaskCompletionSource<JsonRpcMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (isAgent)
        {
            ImmutableInterlocked.TryAdd(ref _agentReplies, id, reply);
        }
        else
        {
            ImmutableInterlocked.TryAdd(ref _hubReplies, id, reply);
        }

        await to.SendMessageAsync(new JsonRpcRequest { Id = id, Method = method, Params = parameters }, cancellationToken);
        return await reply.Task.WaitAsync(cancellationToken);
    }

    private static bool Reply(ref ImmutableDictionary<RequestId, TaskCompletionSource<JsonRpcMessage>> replies, JsonRpcMessage message)
    {
        if (message is not (JsonRpcResponse or JsonRpcError) || message is not JsonRpcMessageWithId { Id: var id } || !ImmutableInterlocked.TryRemove(ref replies, id, out var reply))
        {
            return false;
        }

        reply.TrySetResult(message);
        return true;
    }

    /// <summary>A hub's permission request: its id, the hub's question, and what it asks for, put in the prompt by the bridge.</summary>
    private sealed record Permission(string Request, string Message, string? Capability, string? Session, string? Route)
    {
        public string Question
        {
            get
            {
                var lines = new[] { ("Capability", Capability), ("Session", Session), ("Route", Route) }
                    .Where(static line => line.Item2 is not null)
                    .Select(static line => $"{line.Item1}: {line.Item2}");
                return lines.Any() ? Message + "\n\n" + string.Join('\n', lines) : Message;
            }
        }
    }
}
