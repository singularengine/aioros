using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Aioros.Cli.Tests.Mcp;

/// <summary>
/// An agent whose client declares elicitation and answers each prompt as scripted: a decision it accepts with
/// (<c>once</c>, <c>session</c>, <c>deny</c>), or <c>decline</c> or <c>cancel</c>; every prompt is kept as JSON.
/// </summary>
internal sealed class PromptedAgent(params string[] answers)
{
    private readonly ConcurrentQueue<string> _answers = new(answers);

    public ConcurrentQueue<JsonObject> Asked { get; } = new();

    public McpClientOptions Options => new()
    {
        ProtocolVersion = "2025-11-25",
        Handlers = new McpClientHandlers { ElicitationHandler = AnswerAsync },
    };

    private ValueTask<ElicitResult> AnswerAsync(ElicitRequestParams? request, CancellationToken cancellationToken)
    {
        Asked.Enqueue((JsonObject)JsonSerializer.SerializeToNode(request, McpJsonUtilities.DefaultOptions)!);
        var answer = _answers.TryDequeue(out var next) ? next : "cancel";
        return ValueTask.FromResult(answer is "decline" or "cancel"
            ? new ElicitResult { Action = answer }
            : new ElicitResult { Action = "accept", Content = new Dictionary<string, JsonElement> { ["decision"] = JsonSerializer.SerializeToElement(answer) } });
    }
}
