using System.Diagnostics;
using System.Threading.Channels;

namespace Aioros.Mcp.Preview;

/// <summary>A started app process: its output, line by line, and its exit.</summary>
public interface IAppProcess : IAsyncDisposable
{
    ChannelReader<string> Lines { get; }

    Task Exited { get; }

    void Stop();
}

/// <summary>Starts an app process with its output read line by line, standard output and error alike.</summary>
public sealed class AppProcess : IAppProcess
{
    private readonly Process _process;

    private readonly Channel<string> _lines = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });

    private AppProcess(ProcessStartInfo start)
    {
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.RedirectStandardInput = true;
        _process = new Process { StartInfo = start, EnableRaisingEvents = true };
        _process.OutputDataReceived += (_, line) => Write(line.Data);
        _process.ErrorDataReceived += (_, line) => Write(line.Data);
        _process.Start();
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
        Exited = ExitAsync();
    }

    public ChannelReader<string> Lines => _lines.Reader;

    public Task Exited { get; }

    public static IAppProcess Start(ProcessStartInfo start) => new AppProcess(start);

    public void Stop()
    {
        try
        {
            _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) when (_process.HasExited)
        {
            _lines.Writer.TryComplete();
        }
    }

    public async ValueTask DisposeAsync()
    {
        Stop();
        await Exited;
        _process.Dispose();
    }

    private async Task ExitAsync()
    {
        await _process.WaitForExitAsync();
        _lines.Writer.TryComplete();
    }

    private void Write(string? line)
    {
        if (line is not null)
        {
            _lines.Writer.TryWrite(line);
        }
    }
}
