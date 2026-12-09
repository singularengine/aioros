namespace Aioros.Mcp.Agents;

/// <summary>The app's <c>AGENTS.md</c>, where <c>aioros init-agents</c> writes how agents build the interface with <c>aioros mcp</c>.</summary>
public static class AgentsFile
{
    public const string Name = "AGENTS.md";

    public static Task<bool> WriteAsync(string folder, CancellationToken cancellationToken) => Task.FromResult(false);
}
