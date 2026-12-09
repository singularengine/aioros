namespace Aioros.Targets.Desktop.Design;

/// <summary>
/// The renderer's control channel: a loopback port a tool connects to with its token, sending one JSON command per line
/// and receiving the answers and the frames' announcements, never the frames themselves.
/// </summary>
public sealed class RendererChannel : IAsyncDisposable
{
    private RendererChannel(int port) => Port = port;

    public int Port { get; }

    /// <summary>Raised once a disconnected tool's views are closed, with how many were.</summary>
    public event EventHandler<int>? Released;

    internal void Release(int closed) => Released?.Invoke(this, closed);

    public static Task<RendererChannel> StartAsync(NativeRenderer renderer, string token, int port, Func<Func<Task<System.Text.Json.Nodes.JsonObject>>, Task<System.Text.Json.Nodes.JsonObject>> onUi, CancellationToken cancellationToken) =>
        Task.FromResult(new RendererChannel(port));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
