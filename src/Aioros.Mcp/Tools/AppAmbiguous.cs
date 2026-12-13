using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Aioros.Mcp.Tools;

/// <summary>
/// What <c>aioros mcp</c> serves in a folder with several apps and none chosen: one tool, <c>app_ambiguous</c>, answering
/// the candidate projects and how to choose one, rather than a hub or tools that work on no app.
/// </summary>
public static class AppAmbiguous
{
    public const string Tool = "app_ambiguous";

    public const string Code = "app-ambiguous";

    public static string Message(McpApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return $"{app.Folder} holds several Aioros apps ({string.Join(", ", app.Candidates)}); restart aioros mcp with --project <path> naming one, or in its folder.";
    }

    public static void AddTool(IServiceCollection services, McpApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var tool = McpServerTool.Create(
            () => Answer(app),
            new McpServerToolCreateOptions
            {
                Name = Tool,
                Description = "This folder holds several Aioros apps and none was chosen; answers the candidate projects, so the person can restart aioros mcp with --project naming one.",
                ReadOnly = true,
                OpenWorld = false,
            });
        services.AddMcpServer(options => options.ServerInfo = new() { Name = McpServers.Name, Version = Code }).WithTools([tool]);
    }

    private static CallToolResult Answer(McpApp app) =>
        Answers.Refused(Code, Message(app), new JsonObject { ["candidates"] = new JsonArray([.. app.Candidates.Select(static candidate => (JsonNode)candidate)]) });
}
