using System.Text.Json.Nodes;
using Aioros.Mcp.Tools;
using ModelContextProtocol.Protocol;

namespace Aioros.Mcp.Hub;

/// <summary>
/// A hub's permission request and its answer. A hub answers a tool call it needs the person's leave for with
/// <see cref="Required"/>: an error result whose structured content is
/// <c>{ "error": { "code": "permission-required", "message", "request", "capability", "session", "route" } }</c>. When the
/// agent's client declared elicitation at <c>initialize</c>, <c>aioros mcp</c> asks the person with
/// <c>elicitation/create</c>, reports a decision with the hub's <see cref="AnswerTool"/>
/// (<c>{ "request", "decision" }</c>, the decision <see cref="Once"/>, <see cref="Session"/> or <see cref="Deny"/>), and sends
/// the call again when it was allowed; otherwise the agent gets the permission request as the hub answered it. The
/// prompt shows the hub's message followed by the capability, the session and the route it asks for.
/// <para>
/// <see cref="AnswerTool"/> is the bridge's alone: the bridge removes it from the hub's <c>tools/list</c> answer to the
/// agent and refuses an agent's call to it with an invalid params error, never relaying it, so the decision a hub receives
/// through a bridged session is the person's. A hub must take <see cref="AnswerTool"/> only through the bridge; a hub that
/// other clients reach with the session's token needs its own check that the answer came from the bridge.
/// </para>
/// <para>
/// The bridge refuses an agent's request whose id is still in flight, so the call it sends again is the call the person was
/// asked about. A hub binds each grant to the permission request it answered, its <c>request</c> and its route, and never to
/// the capability alone, so a decision about one call cannot let another through.
/// </para>
/// </summary>
public static class HubPermissions
{
    public const string Code = "permission-required";

    public const string AnswerTool = "permission_answer";

    public const string Once = "once";

    public const string Session = "session";

    public const string Deny = "deny";

    /// <summary>
    /// The permission request a hub answers a call with: its own id for the request, the capability asked for, the
    /// session and the route it is asked for, and the question put to the person.
    /// </summary>
    public static CallToolResult Required(string request, string capability, string session, string route, string message) =>
        Answers.Refused(Code, message, new JsonObject
        {
            ["request"] = request,
            ["capability"] = capability,
            ["session"] = session,
            ["route"] = route,
        });
}
