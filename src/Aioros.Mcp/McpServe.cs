using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Mcp;

/// <summary>What <c>aioros mcp</c> runs with: the app, the session's name, the command that starts a hub, the HTTP handler hubs are reached with, and the tools served when no hub answers.</summary>
public sealed record McpHost(McpApp App, string Name, string? HubCommand, HttpMessageHandler Hub, Action<IServiceCollection> Tools);

/// <summary><c>aioros mcp</c>: a bridge to the repository's hub when one answers or can be started, the tools served alone otherwise.</summary>
public static class McpServe
{
    public static async Task RunAsync(McpHost host, Stream input, Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(host);
        var services = new ServiceCollection();
        host.Tools(services);
        await using var provider = services.BuildServiceProvider();
        await McpServers.RunAsync(provider, input, output, cancellationToken);
    }
}
