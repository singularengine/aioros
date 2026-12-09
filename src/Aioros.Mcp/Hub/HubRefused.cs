using Aioros.Mcp.Tools;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Aioros.Mcp.Hub;

/// <summary>
/// What <c>aioros mcp</c> serves when the repository's hub refuses the session: one tool, <c>hub_refused</c>, answering the
/// hub's refusal, so the agent can tell the person what to do rather than edit the app outside the hub.
/// </summary>
public static class HubRefused
{
    public const string Tool = "hub_refused";

    public static void AddTool(IServiceCollection services, HubRefusal refusal)
    {
        ArgumentNullException.ThrowIfNull(refusal);
        var tool = McpServerTool.Create(
            () => Answer(refusal),
            new McpServerToolCreateOptions
            {
                Name = Tool,
                Description = "The repository's hub refused this agent's session; answers why (the hub's code and message), so the person can close a session or rename the agent and restart aioros mcp.",
                ReadOnly = true,
                OpenWorld = false,
            });
        services.AddMcpServer(options => options.ServerInfo = new() { Name = McpServers.Name, Version = "hub-refused" }).WithTools([tool]);
    }

    private static CallToolResult Answer(HubRefusal refusal) => Answers.Refused(refusal.Code, refusal.Message, refusal.Details);
}
