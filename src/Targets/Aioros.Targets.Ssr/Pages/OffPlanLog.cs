using System.Globalization;
using System.Text;
using System.Threading.Channels;
using Aioros.Pages;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// Appends one tab-separated line per page request it is told of to <see cref="SsrOptions.OffPlanLog"/>: the path, the
/// method, who answered it (<c>plan</c> or <c>engine</c>), why the engine did (<see cref="PlanMisses"/>' reasons, <c>-</c>
/// for the plan), the milliseconds the handler took by the app's <see cref="TimeProvider"/>, and the status. One reader
/// owns the file, fed through a channel, so requests never wait on it.
/// </summary>
internal sealed class OffPlanLog : IAsyncDisposable
{
    private static readonly object Key = new();
    private readonly Channel<string> _lines = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
    private readonly TimeProvider _time;
    private readonly Task _writing;

    public OffPlanLog(string path, TimeProvider time)
    {
        _time = time;
        _writing = Task.Run(() => WriteAsync(path));
    }

    public long Start() => _time.GetTimestamp();

    public static void Note(HttpContext http, string reason) => http.Items.TryAdd(Key, reason);

    public void Answered(HttpContext http, PageDefinition page, long started, bool failed)
    {
        var reason = http.Items.TryGetValue(Key, out var noted) ? noted as string : null;
        var elapsed = _time.GetElapsedTime(started).TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture);
        var status = failed ? "exception" : http.Response.StatusCode.ToString(CultureInfo.InvariantCulture);
        _lines.Writer.TryWrite(string.Join('\t', http.Request.Path.Value ?? page.Route, http.Request.Method, reason is null ? "plan" : "engine", reason ?? "-", elapsed, status));
    }

    private async Task WriteAsync(string path)
    {
        await using var file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read, 4096, useAsync: true);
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

    public async ValueTask DisposeAsync()
    {
        _lines.Writer.TryComplete();
        await _writing;
    }
}
