using System.Threading.Channels;
using Aioros.Mcp.Preview;

namespace Aioros.Cli.Tests.Mcp;

/// <summary>An app process that writes the lines a test gives it and exits when stopped.</summary>
internal sealed class FakeProcess : IAppProcess
{
    private readonly Channel<string> _lines = Channel.CreateUnbounded<string>();

    private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ChannelReader<string> Lines => _lines.Reader;

    public Task Exited => _exited.Task;

    public bool Stopped { get; private set; }

    public void Write(string line) => _lines.Writer.TryWrite(line);

    public void Stop()
    {
        Stopped = true;
        _lines.Writer.TryComplete();
        _exited.TrySetResult();
    }

    public ValueTask DisposeAsync()
    {
        Stop();
        return ValueTask.CompletedTask;
    }
}
