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
/// the call again when it was allowed; otherwise the agent gets the permission request as the hub answered it.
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
