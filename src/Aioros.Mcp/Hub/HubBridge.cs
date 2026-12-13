using System.Threading.Channels;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Aioros.Mcp.Hub;

/// <summary>
/// Relays every JSON-RPC message between the agent's stdio and the hub's Streamable HTTP endpoint with the session's token,
/// with the SDK's transports on both sides and nothing interpreted, as mcp-proxy bridges stdio to HTTP. On a hub that
/// supports it, the session is kept alive with <c>session_alive</c> every 30 seconds; a session the hub stops admitting is
/// opened again once, and a hub that refuses that ends the bridge with its refusal written to the log. A hub's permission
/// request is asked of an agent that can be asked (<see cref="HubPermissions"/>). The session is closed when the agent's
/// stream ends.
/// </summary>
public static class HubBridge
{
    public const string KeepAliveTool = "session_alive";

    public static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(30);

    public static async Task RunAsync(HubSession session, string name, HttpMessageHandler http, Stream input, Stream output, TextWriter log, TimeProvider time, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(log);
        var link = new SessionLink(session, name, http);
        using var authorization = new SessionAuthorization(link, http);
        using var client = new HttpClient(authorization, disposeHandler: false);
        HubRefusal? refused = null;
        await using (var agent = new StreamServerTransport(input, output, McpServers.Name, NullLoggerFactory.Instance))
        await using (var hubTransport = new HttpClientTransport(HubSession.Transport(session.Hub, null), client, NullLoggerFactory.Instance))
        await using (var hub = await hubTransport.ConnectAsync(cancellationToken))
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var keepAlive = KeepAliveAsync(link, authorization, time, started, stop.Token);
            await Task.WhenAny(started.Task, keepAlive);
            var prompts = new PermissionPrompts(agent, hub);
            var asking = prompts.RunAsync(stop.Token);
            var back = PumpAsync(hub, agent, prompts, stop.Token);
            var forward = RelayAsync(agent, hub, prompts, stop.Token);
            if (await Task.WhenAny(forward, link.Refused) == link.Refused)
            {
                refused = await link.Refused;
                await log.WriteLineAsync($"aioros mcp: the hub refused the session '{name}': {refused.Code}: {refused.Message}".AsMemory(), cancellationToken);
            }

            await stop.CancelAsync();
            foreach (var running in (Task[])[forward, back, keepAlive, asking])
            {
                await running.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }

        if (refused is null)
        {
            await link.Session.CloseAsync(http, CancellationToken.None);
        }
    }

    /// <summary>
    /// Calls <c>session_alive</c> now and after every interval on <paramref name="time"/>, when the hub lists it; a hub
    /// that does not, or does not answer, gets no keep-alive. <paramref name="started"/> completes once that is decided and
    /// the first call answered, before the agent's messages are relayed.
    /// </summary>
    private static async Task KeepAliveAsync(SessionLink link, HttpMessageHandler authorization, TimeProvider time, TaskCompletionSource started, CancellationToken cancellationToken)
    {
        try
        {
            var ticks = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
            using var timer = time.CreateTimer(static writer => ((ChannelWriter<bool>)writer!).TryWrite(true), ticks.Writer, KeepAlive, KeepAlive);
            using var client = new HttpClient(authorization, disposeHandler: false);
            await using var transport = new HttpClientTransport(HubSession.Transport(link.Session.Hub, null), client, NullLoggerFactory.Instance);
            await using var mcp = await QuietlyAsync(() => McpClient.CreateAsync(transport, cancellationToken: cancellationToken));
            if (mcp is null || await QuietlyAsync(async () => await mcp.ListToolsAsync(cancellationToken: cancellationToken)) is not { } tools || !tools.Any(static tool => tool.Name == KeepAliveTool))
            {
                return;
            }

            var every = new Dictionary<string, object?> { ["every"] = (int)KeepAlive.TotalSeconds };
            await QuietlyAsync(() => mcp.CallToolAsync(KeepAliveTool, every, cancellationToken: cancellationToken).AsTask());
            started.TrySetResult();
            while (await ticks.Reader.WaitToReadAsync(cancellationToken) && ticks.Reader.TryRead(out _))
            {
                await QuietlyAsync(() => mcp.CallToolAsync(KeepAliveTool, every, cancellationToken: cancellationToken).AsTask());
            }
        }
        finally
        {
            started.TrySetResult();
        }
    }

    private static async Task<T?> QuietlyAsync<T>(Func<Task<T>> call)
        where T : class
    {
        try
        {
            return await call();
        }
        catch (Exception failure) when (failure is HttpRequestException or McpException or IOException)
        {
            return null;
        }
    }

    /// <summary>Relays the agent's messages to the hub; a request the hub does not take is answered to the agent as an error.</summary>
    private static async Task RelayAsync(StreamServerTransport agent, ITransport hub, PermissionPrompts prompts, CancellationToken cancellationToken)
    {
        await foreach (var message in agent.MessageReader.ReadAllAsync(cancellationToken))
        {
            if (await prompts.FromAgentAsync(message, cancellationToken))
            {
                continue;
            }

            try
            {
                await hub.SendMessageAsync(message, cancellationToken);
            }
            catch (Exception failure) when (failure is HttpRequestException or McpException or IOException or OperationCanceledException && message is JsonRpcRequest)
            {
                var request = (JsonRpcRequest)message;
                prompts.Settle(request.Id);
                await agent.SendMessageAsync(new JsonRpcError { Id = request.Id, Error = new JsonRpcErrorDetail { Code = (int)McpErrorCode.InternalError, Message = "The hub did not take the request: " + failure.Message } }, CancellationToken.None);
                cancellationToken.ThrowIfCancellationRequested();
            }
        }
    }

    private static async Task PumpAsync(ITransport from, StreamServerTransport to, PermissionPrompts prompts, CancellationToken cancellationToken)
    {
        await foreach (var message in from.MessageReader.ReadAllAsync(cancellationToken))
        {
            if (prompts.FromHub(message) is { } relayed)
            {
                await to.SendMessageAsync(relayed, cancellationToken);
            }
        }
    }
}
