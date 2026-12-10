using Aioros.DevTools;
using Aioros.DevTools.Browser;
using Aioros.Mcp.Editing;

namespace Aioros.Mcp.Preview;

/// <summary>The browser's view of the running app: a PNG of a path at a frame's size and theme, or none when no browser is found.</summary>
public interface IWebFrames
{
    Task<byte[]?> CaptureAsync(Uri app, string path, Frame frame, CancellationToken cancellationToken);
}

/// <summary>
/// The web frames of a headless Chromium (<c>Aioros.DevTools</c>), started by the first capture and kept for the next:
/// one page in a browser context of its own, loaded with the design header (the development token and the theme), the design user, if any, and
/// <c>window.aiorosDesign</c> set, so the page shows no fault overlay; none when no Chromium is found.
/// </summary>
public sealed class BrowserFrames : IWebFrames, IAsyncDisposable
{
    private readonly string _token;

    private readonly ChromiumOptions? _options;

    private Task<Opened?>? _opened;

    private Task _last = Task.CompletedTask;

    private readonly string? _designUser;

    private int _process;

    public BrowserFrames(string token, ChromiumOptions? options = null, string? designUser = null)
    {
        _token = token;
        _options = options;
        _designUser = designUser;
    }

    /// <summary>The browser's process once the first capture started it; none before, or when no Chromium was found.</summary>
    public int? BrowserProcess => Volatile.Read(ref _process) is > 0 and var process ? process : null;

    /// <summary>Captures one path after another, since the frames share one page and the first starts the browser.</summary>
    public async Task<byte[]?> CaptureAsync(Uri app, string path, Frame frame, CancellationToken cancellationToken)
    {
        var turn = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var previous = Interlocked.Exchange(ref _last, turn.Task);
        try
        {
            await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            return await CaptureAloneAsync(app, path, frame, cancellationToken);
        }
        finally
        {
            turn.TrySetResult();
        }
    }

    private async Task<byte[]?> CaptureAloneAsync(Uri app, string path, Frame frame, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(frame);
        _opened ??= OpenAsync(_options);
        if (await _opened is not { } opened)
        {
            return null;
        }

        var page = opened.Target.Page;
        await page.SetViewportAsync(frame.Width, frame.Height, 1, cancellationToken);
        await page.SetColorSchemeAsync(frame.Theme, cancellationToken);
        var headers = new Dictionary<string, string> { ["X-Aioros-Design"] = $"token={_token}; theme={frame.Theme}" };
        if (_designUser is { Length: > 0 })
        {
            headers[AppClient.DesignUserHeader] = _designUser;
        }

        await page.SetHeadersAsync(headers, cancellationToken);
        await page.NavigateAsync(new Uri(app, path), cancellationToken);
        return await page.CaptureAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (Volatile.Read(ref _opened) is { } opening && await opening is { } opened)
        {
            await opened.Chromium.DisposeAsync();
        }
    }

    private async Task<Opened?> OpenAsync(ChromiumOptions? options)
    {
        Chromium chromium;
        try
        {
            chromium = await Chromium.LaunchAsync(options, CancellationToken.None);
        }
        catch (DevToolsException failure) when (failure.Code == DevToolsException.BrowserUnavailable)
        {
            return null;
        }

        Volatile.Write(ref _process, chromium.ProcessId);
        var context = await chromium.Browser.CreateContextAsync(CancellationToken.None);
        var target = await chromium.Browser.CreateTargetAsync(context, new TargetOptions(null, new Frame().Width, new Frame().Height), CancellationToken.None);
        return new Opened(chromium, target);
    }

    private sealed record Opened(Chromium Chromium, DevToolsTarget Target);
}
