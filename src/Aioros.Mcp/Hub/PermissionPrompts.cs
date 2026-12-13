using System.Collections.Immutable;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Aioros.Mcp.Hub;

/// <summary>
/// The bridge's side of <see cref="HubPermissions"/>: it keeps the agent's tool calls while the agent can be asked, takes
/// the hub's permission requests out of the stream, asks them one at a time, and relays each answer, its own requests'
/// replies never reaching the other side.
/// </summary>
internal sealed class PermissionPrompts(StreamServerTransport agent, ITransport hub)
{
    private const string Ids = "aioros-bridge-";

    private readonly Channel<(JsonRpcRequest Call, JsonRpcResponse Refused, string Request, string Message)> _asked = Channel.CreateUnbounded<(JsonRpcRequest, JsonRpcResponse, string, string)>();

    private ImmutableDictionary<RequestId, JsonRpcRequest> _calls = ImmutableDictionary<RequestId, JsonRpcRequest>.Empty;

    private ImmutableDictionary<RequestId, TaskCompletionSource<JsonRpcMessage>> _replies = ImmutableDictionary<RequestId, TaskCompletionSource<JsonRpcMessage>>.Empty;

    private int _elicits;

    private long _sent;

    /// <summary>Reads a message from the agent; answers whether it was a reply to the bridge, which goes no further.</summary>
    public bool FromAgent(JsonRpcMessage message)
    {
        switch (message)
        {
            case JsonRpcRequest { Method: RequestMethods.Initialize } initialize:
                Volatile.Write(ref _elicits, Elicits(initialize.Params) ? 1 : 0);
                return false;
            case JsonRpcRequest { Method: RequestMethods.ToolsCall } call when Volatile.Read(ref _elicits) == 1:
                ImmutableInterlocked.Update(ref _calls, static (calls, call) => calls.SetItem(call.Id, call), call);
                return false;
            default:
                return Reply(message);
        }
    }

    /// <summary>Reads a message from the hub; answers whether the bridge took it: a reply to the bridge, or a permission request it asks.</summary>
    public bool FromHub(JsonRpcMessage message)
    {
        if (Reply(message))
        {
            return true;
        }

        if (message is JsonRpcError { Id: var failed })
        {
            ImmutableInterlocked.TryRemove(ref _calls, failed, out _);
        }

        return message is JsonRpcResponse response
            && ImmutableInterlocked.TryRemove(ref _calls, response.Id, out var call)
            && Permission(response.Result) is { } permission
            && _asked.Writer.TryWrite((call, response, permission.Request, permission.Message));
    }

    /// <summary>Asks each permission request in turn until <paramref name="cancellationToken"/> ends the bridge.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await foreach (var (call, refused, request, message) in _asked.Reader.ReadAllAsync(cancellationToken))
        {
            if (!await AllowedAsync(request, message, cancellationToken))
            {
                await agent.SendMessageAsync(refused, cancellationToken);
                continue;
            }

            try
            {
                await hub.SendMessageAsync(call, cancellationToken);
            }
            catch (Exception failure) when (failure is HttpRequestException or McpException or IOException)
            {
                await agent.SendMessageAsync(refused, cancellationToken);
            }
        }
    }

    private static bool Elicits(JsonNode? parameters) =>
        parameters?["capabilities"]?["elicitation"] is JsonObject elicitation && (elicitation.Count == 0 || elicitation.ContainsKey("form"));

    private static (string Request, string Message)? Permission(JsonNode? result) =>
        result?["isError"]?.GetValueKind() == System.Text.Json.JsonValueKind.True
        && result["structuredContent"]?["error"] is JsonObject error
        && Text(error["code"]) == HubPermissions.Code
        && Text(error["request"]) is { } request
        && Text(error["message"]) is { } message
            ? (request, message)
            : null;

    private static string? Decision(JsonRpcMessage answer) =>
        answer is JsonRpcResponse { Result: { } result }
        && Text(result["action"]) == "accept"
        && Text(result["content"]?["decision"]) is (HubPermissions.Once or HubPermissions.Session or HubPermissions.Deny) and var decision
            ? decision
            : null;

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static JsonObject Prompt(string message) => new()
    {
        ["message"] = message,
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

    private async Task<bool> AllowedAsync(string request, string message, CancellationToken cancellationToken)
    {
        try
        {
            if (Decision(await AskAsync(agent, RequestMethods.ElicitationCreate, Prompt(message), cancellationToken)) is not { } decision)
            {
                return false;
            }

            var answer = new JsonObject { ["name"] = HubPermissions.AnswerTool, ["arguments"] = new JsonObject { ["request"] = request, ["decision"] = decision } };
            var reported = await AskAsync(hub, RequestMethods.ToolsCall, answer, cancellationToken);
            return decision != HubPermissions.Deny && reported is JsonRpcResponse { Result: var result } && result?["isError"]?.GetValueKind() != System.Text.Json.JsonValueKind.True;
        }
        catch (Exception failure) when (failure is HttpRequestException or McpException or IOException)
        {
            return false;
        }
    }

    private async Task<JsonRpcMessage> AskAsync(ITransport to, string method, JsonObject parameters, CancellationToken cancellationToken)
    {
        var id = new RequestId(Ids + Interlocked.Increment(ref _sent));
        var reply = new TaskCompletionSource<JsonRpcMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        ImmutableInterlocked.TryAdd(ref _replies, id, reply);
        await to.SendMessageAsync(new JsonRpcRequest { Id = id, Method = method, Params = parameters }, cancellationToken);
        return await reply.Task.WaitAsync(cancellationToken);
    }

    private bool Reply(JsonRpcMessage message)
    {
        if (message is not (JsonRpcResponse or JsonRpcError) || message is not JsonRpcMessageWithId { Id: var id } || !ImmutableInterlocked.TryRemove(ref _replies, id, out var reply))
        {
            return false;
        }

        reply.TrySetResult(message);
        return true;
    }
}
