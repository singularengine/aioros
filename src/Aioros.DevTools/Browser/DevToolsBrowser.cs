using Aioros.DevTools.Attaching;
using Aioros.DevTools.Pages;
using Aioros.DevTools.Protocol;

namespace Aioros.DevTools.Browser;

/// <summary>
/// How a target opens: its first page, its size in CSS pixels, its device scale, its color scheme (<c>light</c> or
/// <c>dark</c>), the headers its requests carry, touch, whether <c>window.aiorosDesign</c> is set before the page's
/// scripts, so an Aioros page shows no fault overlay and reports its failures to the tool instead, whether it emulates a
/// mobile device (<see cref="DeviceEmulation.Mobile"/>), the user agent it announces, and the only origins it may reach
/// besides its first page's (<see cref="DevToolsPage.AllowOriginsAsync"/>), every origin when none are given.
/// </summary>
public sealed record TargetOptions(Uri? Url, int Width, int Height, double Scale = 1, string ColorScheme = "light", IReadOnlyDictionary<string, string>? Headers = null, bool Touch = false, bool Design = true, bool Mobile = false, string? UserAgent = null, IReadOnlyList<Uri>? AllowedOrigins = null);

/// <summary>
/// A target: its id, its browser context, its endpoint for another process (the tool's own loopback endpoint,
/// <c>ws://127.0.0.1:&lt;port&gt;/devtools/page/&lt;id&gt;?token=&lt;token&gt;</c>, which relays that process to this target
/// alone), and the page this connection drives.
/// </summary>
public sealed record DevToolsTarget(string Id, string Context, Uri Endpoint, DevToolsPage Page);

/// <summary>
/// A browser's DevTools connection: browser contexts (one per view, so no two share cookies or storage), targets opened in
/// them, and their pages as flattened sessions of this one connection. Another process reaches a target only through
/// <see cref="DevToolsTarget.Endpoint"/>, with the tool's token.
/// </summary>
public sealed class DevToolsBrowser : IAsyncDisposable
{
    public const string DesignScript = "window.aiorosDesign = window.aiorosDesign || {};";

    private readonly DevToolsConnection _connection;

    private readonly TargetEndpoints _endpoints;

    internal DevToolsBrowser(DevToolsConnection connection, TimeProvider time)
    {
        _connection = connection;
        _endpoints = new TargetEndpoints(connection, time);
    }

    /// <summary>Connects to the DevTools endpoint of a browser another process started (<c>ws://…/devtools/browser/&lt;id&gt;</c>).</summary>
    public static async Task<DevToolsBrowser> ConnectAsync(Uri endpoint, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        return new DevToolsBrowser(await DevToolsConnection.ConnectAsync(endpoint, ownsPage: false, cancellationToken), TimeProvider.System);
    }

    /// <summary>The browser's product and protocol versions (<c>Browser.getVersion</c>).</summary>
    public async Task<string> VersionAsync(CancellationToken cancellationToken) =>
        (await _connection.SendAsync(null, "Browser.getVersion", null, cancellationToken)).GetProperty("product").GetString() ?? string.Empty;

    /// <summary>A new browser context, disposed with this connection if it is not disposed first.</summary>
    public async Task<string> CreateContextAsync(CancellationToken cancellationToken)
    {
        var answer = await _connection.SendAsync(null, "Target.createBrowserContext", static json => json.WriteBoolean("disposeOnDetach"u8, true), cancellationToken);
        return answer.GetProperty("browserContextId").GetString()!;
    }

    /// <summary>Disposes a browser context and closes its targets.</summary>
    public Task DisposeContextAsync(string context, CancellationToken cancellationToken) =>
        _connection.SendAsync(null, "Target.disposeBrowserContext", json => json.WriteString("browserContextId"u8, context), cancellationToken);

    /// <summary>Opens a target in <paramref name="context"/> as <paramref name="options"/> say, and answers once its first page loaded.</summary>
    public async Task<DevToolsTarget> CreateTargetAsync(string context, TargetOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        var created = await _connection.SendAsync(null, "Target.createTarget", json =>
        {
            json.WriteString("url"u8, "about:blank");
            json.WriteString("browserContextId"u8, context);
        }, cancellationToken);
        var id = created.GetProperty("targetId").GetString()!;
        var attached = await _connection.SendAsync(null, "Target.attachToTarget", json =>
        {
            json.WriteString("targetId"u8, id);
            json.WriteBoolean("flatten"u8, true);
        }, cancellationToken);
        var page = _connection.Attach(attached.GetProperty("sessionId").GetString()!, target: id, context: context);
        await page.SendAsync("Page.enable", null, cancellationToken);
        await page.EmulateAsync(new DeviceEmulation(options.Width, options.Height, options.Scale, options.Mobile, options.Touch, options.UserAgent), cancellationToken);
        await page.SetColorSchemeAsync(options.ColorScheme, cancellationToken);
        if (options.Headers is { Count: > 0 } headers)
        {
            await page.SetHeadersAsync(headers, cancellationToken);
        }

        if (options.AllowedOrigins is { } origins)
        {
            await page.AllowOriginsAsync(options.Url is { } own ? [own, .. origins] : origins, cancellationToken);
        }

        if (options.Design)
        {
            await page.AddStartScriptAsync(DesignScript, cancellationToken);
        }

        if (options.Url is { } url)
        {
            await page.NavigateAsync(url, cancellationToken);
        }

        return new DevToolsTarget(id, context, _endpoints.Open(id), page);
    }

    /// <summary>Closes a target and answers once its page's session detached, as Chrome acknowledges the close before the target is gone: its pending and later commands fail with <c>target-gone</c> (DEVTOOLS-11).</summary>
    public async Task CloseTargetAsync(string target, CancellationToken cancellationToken)
    {
        _endpoints.Close(target);
        var page = _connection.PageOfTarget(target);
        await _connection.SendAsync(null, "Target.closeTarget", json => json.WriteString("targetId"u8, target), cancellationToken);
        if (page is not null)
        {
            await page.Lost.WaitAsync(cancellationToken);
        }
    }

    /// <summary>Asks the browser to close, answering once it agreed.</summary>
    public Task CloseAsync(CancellationToken cancellationToken) =>
        _connection.SendAsync(null, "Browser.close", null, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await _endpoints.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
