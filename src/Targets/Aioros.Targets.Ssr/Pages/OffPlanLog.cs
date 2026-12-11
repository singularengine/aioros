using System.Globalization;
using System.Text;
using System.Threading.Channels;
using Aioros.Pages;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// Appends one tab-separated line per page request it is told of to <see cref="SsrOptions.OffPlanLog"/>: the page's
/// route template (never the request's path, whose parameters may be capabilities and whose decoded characters could
/// write lines of their own), the method, who answered it (<c>plan</c> or <c>engine</c>), why the engine did
/// (<see cref="PlanMisses"/>' reasons, <c>-</c> for the plan), the milliseconds the handler took by the app's
/// <see cref="TimeProvider"/>, and the status. One reader owns the file, created readable by its owner only where the
/// system allows, fed through a bounded channel that drops lines when full, so requests never wait on it; when the file
/// cannot be opened or written, one warning names it and the log takes no more lines (SSR-492, SSR-493).
/// </summary>
internal sealed class OffPlanLog : IAsyncDisposable
{
    private static readonly object Key = new();

    private static readonly Action<ILogger, string, Exception?> Failed =
        LoggerMessage.Define<string>(LogLevel.Warning, new EventId(3, "OffPlanLogFailed"), "The off-plan log {Path} cannot be written; it takes no more lines");

    private readonly Channel<string> _lines = Channel.CreateBounded<string>(new BoundedChannelOptions(4096) { SingleReader = true, FullMode = BoundedChannelFullMode.DropWrite });
    private readonly TimeProvider _time;
    private readonly Task _writing;

    public OffPlanLog(string path, TimeProvider time, ILogger? log = null)
    {
        _time = time;
        _writing = Task.Run(() => WriteAsync(path, log));
    }

    public long Start() => _time.GetTimestamp();

    public static void Note(HttpContext http, string reason) => http.Items.TryAdd(Key, reason);

    public void Answered(HttpContext http, PageDefinition page, long started, bool failed)
    {
        var reason = http.Items.TryGetValue(Key, out var noted) ? noted as string : null;
        var elapsed = _time.GetElapsedTime(started).TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture);
        var status = failed ? "exception" : http.Response.StatusCode.ToString(CultureInfo.InvariantCulture);
        _lines.Writer.TryWrite(string.Join('\t', page.Route, http.Request.Method, reason is null ? "plan" : "engine", reason ?? "-", elapsed, status));
    }

    private async Task WriteAsync(string path, ILogger? log)
    {
        try
        {
            await using var file = new FileStream(path, Options());
            await using var writer = new StreamWriter(file, new UTF8Encoding(false));
            await foreach (var line in _lines.Reader.ReadAllAsync())
            {
                await writer.WriteLineAsync(line);
                if (!_lines.Reader.TryPeek(out _))
                {
                    await writer.FlushAsync();
                }
            }
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _lines.Writer.TryComplete();
            if (log is not null)
            {
                Failed(log, path, error);
            }
        }
    }

    private static FileStreamOptions Options()
    {
        var options = new FileStreamOptions { Mode = FileMode.Append, Access = FileAccess.Write, Share = FileShare.Read, Options = FileOptions.Asynchronous };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        return options;
    }

    public async ValueTask DisposeAsync()
    {
        _lines.Writer.TryComplete();
        await _writing;
    }
}
