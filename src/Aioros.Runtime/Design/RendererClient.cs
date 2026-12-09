using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace Aioros.Runtime.Design;

/// <summary>A tool's connection to a native renderer's control channel: commands and their answers, and the frames' announcements.</summary>
public sealed class RendererClient : IAsyncDisposable
{
    private readonly Channel<JsonObject> _events = Channel.CreateUnbounded<JsonObject>();

    private RendererClient()
    {
    }

    public ChannelReader<JsonObject> Events => _events.Reader;

    public Task Closed => Task.CompletedTask;

    /// <summary>Why the renderer refused the connection, such as <c>token-refused</c>; none when it accepted it.</summary>
    public string? Refusal { get; private set; }

    public static Task<RendererClient> ConnectAsync(int port, string token, CancellationToken cancellationToken) => Task.FromResult(new RendererClient());

    public Task<JsonObject> SendAsync(JsonObject command, CancellationToken cancellationToken) => Task.FromResult(new JsonObject());

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
