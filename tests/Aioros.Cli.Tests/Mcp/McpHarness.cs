using System.IO.Pipelines;
using System.Text;
using System.Text.Json;
using Aioros.Mcp;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Aioros.Cli.Tests.Mcp;

/// <summary>An MCP client talking to a server over in-memory pipes, as an agent talks to <c>aioros mcp</c> over stdio, with every byte the server wrote kept.</summary>
internal sealed class McpHarness : IAsyncDisposable
{
    private readonly Pipe _toServer = new();

    private readonly Pipe _toClient = new();

    private readonly CancellationTokenSource _stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

    private readonly RecordingStream _output;

    private Task _server = Task.CompletedTask;

    private McpHarness()
    {
        _output = new RecordingStream(_toClient.Writer.AsStream());
    }

    public McpClient Client { get; private set; } = null!;

    /// <summary>The server's run, which completes when it ends.</summary>
    public Task Server => _server;

    public Stream ServerInput => _toServer.Reader.AsStream();

    public Stream ServerOutput => _output;

    /// <summary>Everything the server wrote to its output.</summary>
    public string Output => _output.Text;

    public static Task<McpHarness> ServeAsync(Action<IServiceCollection> tools) =>
        StartAsync(harness => McpServers.RunAsync(Provider(tools), harness.ServerInput, harness.ServerOutput, harness._stop.Token));

    public static async Task<McpHarness> StartAsync(Func<McpHarness, Task> server, McpClientOptions? options = null)
    {
        var harness = new McpHarness();
        harness._server = Task.Run(() => server(harness));
        harness.Client = await McpClient.CreateAsync(new StreamClientTransport(harness._toServer.Writer.AsStream(), harness._toClient.Reader.AsStream(), null), options, cancellationToken: TestContext.Current.CancellationToken);
        return harness;
    }

    public async Task<(CallToolResult Result, JsonElement Json)> CallAsync(string tool, Dictionary<string, object?>? arguments = null)
    {
        var result = await Client.CallToolAsync(tool, arguments ?? [], cancellationToken: TestContext.Current.CancellationToken);
        var text = result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text ?? "{}";
        return (result, JsonElement.Parse(text));
    }

    /// <summary>Ends the agent's stream and waits for the server to finish.</summary>
    public async Task EndAsync()
    {
        await Client.DisposeAsync();
        await _toServer.Writer.CompleteAsync();
        await _server;
    }

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync();
        await _toServer.Writer.CompleteAsync();
        await _stop.CancelAsync();
        try
        {
            await _server;
        }
        catch (OperationCanceledException)
        {
        }

        _stop.Dispose();
    }

    private static ServiceProvider Provider(Action<IServiceCollection> tools)
    {
        var services = new ServiceCollection();
        tools(services);
        return services.BuildServiceProvider();
    }

    private sealed class RecordingStream(Stream inner) : Stream
    {
        private readonly MemoryStream _written = new();

        public string Text => Encoding.UTF8.GetString(_written.ToArray());

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Flush() => inner.Flush();

        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
        {
            _written.Write(buffer, offset, count);
            inner.Write(buffer, offset, count);
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _written.Write(buffer.Span);
            await inner.WriteAsync(buffer, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
                _written.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
