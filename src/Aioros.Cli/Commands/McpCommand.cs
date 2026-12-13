using Aioros.Mcp;
using Aioros.Mcp.Agents;
using Aioros.Mcp.Hub;
using Aioros.Mcp.Preview;

namespace Aioros.Cli.Commands;

/// <summary><c>aioros mcp</c> and <c>aioros init-agents</c>, which run themselves rather than through a plan: the MCP server owns standard output.</summary>
public static class McpCommand
{
    public static bool Runs(IReadOnlyList<string> args) =>
        args.Count > 0 && args[0] is "mcp" or "init-agents" && !args.Skip(1).Any(static arg => arg is "--help" or "-h");

    public static async Task<int> RunAsync(IReadOnlyList<string> args, string folder, AppFolder found, string version, string token)
    {
        ArgumentNullException.ThrowIfNull(args);
        var (resolved, problem) = Resolve(args, folder, found, version);
        if (resolved is not { } app)
        {
            await Console.Error.WriteAsync(problem);
            return 1;
        }

        if (args[0] == "init-agents")
        {
            var written = await AgentsFile.WriteAsync(app.Root, CancellationToken.None);
            await Console.Out.WriteLineAsync(written ? $"Wrote the sections {AgentsFile.Name} lacked: aioros mcp, web patterns, client and server code." : $"{AgentsFile.Name} already has the aioros mcp, web patterns and client and server code sections.");
            return 0;
        }

        var name = Option(args, "--name") ?? Path.GetFileName(Path.GetFullPath(folder));
        var designUser = DesignUser(Option(args, "--user"), Option(args, "--roles"));
        await using var preview = new WatchPreview(app, PreviewLaunch.Development(DotnetHost.Path, token), Console.Error);
        await using var native = args.Contains("--native") ? new RendererPreview(app, PreviewLaunch.Development(DotnetHost.Path, token), Console.Error, designUser) : null;
        if (native is not null)
        {
            _ = native.StartAsync(CancellationToken.None).AsTask();
        }

        using var http = new SocketsHttpHandler();
        var host = new McpHost(app, name, Environment.GetEnvironmentVariable(McpServe.HubVariable), http, services => McpServers.AddAiorosTools(services, app, preview, http, token, designUser, native: native), Console.Error, User: HubUser.Of(Option(args, "--user"), Option(args, "--roles")));
        await using var input = Console.OpenStandardInput();
        await using var output = Console.OpenStandardOutput();
        await McpServe.RunAsync(host, input, output, CancellationToken.None);
        return 0;
    }

    /// <summary>
    /// The app <c>aioros mcp</c> works on: the project <c>--project</c> names, relative to the folder, or the one found
    /// there, with the candidates when the folder holds several; a problem when <c>--project</c> names no project file.
    /// </summary>
    public static (McpApp? App, string? Problem) Resolve(IReadOnlyList<string> args, string folder, AppFolder found, string version)
    {
        ArgumentNullException.ThrowIfNull(found);
        if (Option(args, "--project") is not { } chosen)
        {
            return (new McpApp(folder, found.Project, version) { Candidates = [.. found.Candidates] }, null);
        }

        var path = Path.GetFullPath(Path.Combine(folder, chosen));
        return File.Exists(path) && path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
            ? (new McpApp(folder, Path.GetRelativePath(folder, path), version), null)
            : (null, $"--project names no project file: {path}\n");
    }

    private static string? Option(IReadOnlyList<string> args, string name) => args.SkipWhile(arg => arg != name).Skip(1).FirstOrDefault();

    /// <summary>The design user guarded pages are checked and rendered as: <c>--user</c> (or <c>designer</c>) with <c>--roles</c>; none without either.</summary>
    public static string? DesignUser(string? user, string? roles) =>
        HubUser.Of(user, roles) is { } designer ? $"{designer.Name}; {string.Join(", ", designer.Roles)}" : null;
}
