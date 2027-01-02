using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// Appends one tab-separated line per page request it is told of to <see cref="SsrOptions.OffPlanLog"/>: the page's
/// route template (never the request's path, whose parameters may be capabilities and whose decoded characters could
/// write lines of their own), the method, who answered it (<c>plan</c> or <c>engine</c>), why the engine did
/// (<see cref="PlanMisses"/>' reasons, <c>-</c> for the plan), the milliseconds the handler took by the app's
/// <see cref="TimeProvider"/>, and the status; an engine line adds what left the plan when it is known (SSR-1017): the
/// fields and buttons a refusal names (<c>f1530831926</c>, <c>12|</c>), then the field a post changed and the button it
/// pressed, or the place in the XAML of the slot that missed (<c>Page.axaml(15,12)</c>), made of those tokens only, so no
/// other character a visitor chose reaches the file. One reader owns the file, created readable by its owner only where the
/// system allows, fed through a bounded channel that drops lines when full, so requests never wait on it; when the file
/// cannot be opened or written, one warning names it and the log takes no more lines (SSR-492, SSR-493).
/// </summary>
internal sealed partial class OffPlanLog : IAsyncDisposable
{
    private const int MostNames = 8;

    private static readonly object Key = new();

    private static readonly object PostedKey = new();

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

    /// <summary>Notes why the engine answers the request, and what left the plan when the reason's detail names it; the first reason noted stands.</summary>
    public static void Note(HttpContext http, string reason, string? detail = null) => http.Items.TryAdd(Key, new Noted(reason, Names(detail)));

    /// <summary>Notes what a post changed (<c>_chg</c>) and pressed (<c>_btn</c>), which an engine line names after what its reason names.</summary>
    public static void Posted(HttpContext http, IReadOnlyDictionary<string, string> form)
    {
        var changed = form.TryGetValue(PlanForms.ChangeField, out var field) ? "f" + field : null;
        var pressed = form.TryGetValue(PlanForms.ButtonField, out var button) ? button : null;
        http.Items[PostedKey] = Names(string.Join(' ', new[] { changed, pressed }.OfType<string>()));
    }

    public void Answered(HttpContext http, PageDefinition page, long started, bool failed)
    {
        var noted = http.Items.TryGetValue(Key, out var value) ? value as Noted : null;
        var elapsed = _time.GetElapsedTime(started).TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture);
        var status = failed ? "exception" : http.Response.StatusCode.ToString(CultureInfo.InvariantCulture);
        var line = string.Join('\t', page.Route, http.Request.Method, noted is null ? "plan" : "engine", noted?.Reason ?? "-", elapsed, status);
        var names = noted is null ? null : Names(string.Join(' ', noted.Tokens, http.Items.TryGetValue(PostedKey, out var posted) ? posted as string : null));
        _lines.Writer.TryWrite(names is null ? line : line + "\t" + names);
    }

    /// <summary>The tokens of a detail that name a field (<c>f</c> and its id), a button (its number and a bar) or a XAML place, at most <see cref="MostNames"/>, or nothing.</summary>
    internal static string? Names(string? detail) =>
        detail is null ? null
        : Named().Matches(detail).Select(static match => match.Value).Distinct(StringComparer.Ordinal).Take(MostNames).ToList() is { Count: > 0 } names ? string.Join(' ', names)
        : null;

    [GeneratedRegex(@"(?<![\w|(])(?:f[0-9]{1,10}(?![\w(])|[0-9]{1,10}\||[A-Za-z]{1,32}\.axaml\([0-9]{1,6},[0-9]{1,6}\))", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Named();

    private sealed record Noted(string Reason, string? Tokens);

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
