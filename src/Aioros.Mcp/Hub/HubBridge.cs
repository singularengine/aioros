using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Aioros.Mcp.Hub;

/// <summary>
/// Relays every JSON-RPC message between the agent's stdio and the hub's Streamable HTTP endpoint with the session's token,
/// with the SDK's transports on both sides and nothing interpreted, as mcp-proxy bridges stdio to HTTP; the session is
/// closed when the agent's stream ends.
/// </summary>
public static class HubBridge
{
    public static async Task RunAsync(HubSession session, HttpMessageHandler http, Stream input, Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        using var client = new HttpClient(http, disposeHandler: false);
        await using (var agent = new StreamServerTransport(input, output, McpServers.Name, NullLoggerFactory.Instance))
        await using (var hubTransport = new HttpClientTransport(HubSession.Transport(session.Hub, session.Token), client, NullLoggerFactory.Instance))
        await using (var hub = await hubTransport.ConnectAsync(cancellationToken))
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var back = PumpAsync(hub, agent, stop.Token);
            await PumpAsync(agent, hub, stop.Token);
            await stop.CancelAsync();
            try
            {
                await back;
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
            }
        }

        await session.CloseAsync(http, CancellationToken.None);
    }

    private static async Task PumpAsync(ITransport from, ITransport to, CancellationToken cancellationToken)
    {
        await foreach (var message in from.MessageReader.ReadAllAsync(cancellationToken))
        {
            await to.SendMessageAsync(message, cancellationToken);
        }
    }
}
