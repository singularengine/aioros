using Aioros.Mcp;
using Aioros.Mcp.Agents;
using Aioros.Mcp.Preview;

namespace Aioros.Cli.Commands;

/// <summary><c>aioros mcp</c> and <c>aioros init-agents</c>, which run themselves rather than through a plan: the MCP server owns standard output.</summary>
public static class McpCommand
{
    public static bool Runs(IReadOnlyList<string> args) =>
        args.Count > 0 && args[0] is "mcp" or "init-agents" && !args.Skip(1).Any(static arg => arg is "--help" or "-h");

    public static async Task<int> RunAsync(IReadOnlyList<string> args, string folder, string? project, string version, string token)
    {
        ArgumentNullException.ThrowIfNull(args);
        var app = new McpApp(folder, project, version);
        if (args[0] == "init-agents")
        {
            var written = await AgentsFile.WriteAsync(app.Root, CancellationToken.None);
            await Console.Out.WriteLineAsync(written ? $"Wrote the aioros mcp section into {AgentsFile.Name}." : $"{AgentsFile.Name} already has the aioros mcp section.");
            return 0;
        }

        var name = args.SkipWhile(static arg => arg != "--name").Skip(1).FirstOrDefault() ?? Path.GetFileName(Path.GetFullPath(folder));
        await using var preview = new WatchPreview(app, PreviewLaunch.Development(DotnetHost.Path, token), Console.Error);
        using var http = new SocketsHttpHandler();
        var host = new McpHost(app, name, Environment.GetEnvironmentVariable(McpServe.HubVariable), http, services => McpServers.AddAiorosTools(services, app, preview, http, token), Console.Error);
        await using var input = Console.OpenStandardInput();
        await using var output = Console.OpenStandardOutput();
        await McpServe.RunAsync(host, input, output, CancellationToken.None);
        return 0;
    }
}
