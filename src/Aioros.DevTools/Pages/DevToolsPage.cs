using System.Buffers;
using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Aioros.DevTools.Protocol;

namespace Aioros.DevTools.Pages;

/// <summary>
/// One page over DevTools: a session of a browser's connection, or the page's own endpoint
/// (<c>ws://…/devtools/page/&lt;id&gt;</c>) that <see cref="ConnectAsync"/> opens. It navigates, emulates a size, a color
/// scheme and headers, streams a screencast at a <see cref="ScreencastRate"/>, takes exact captures and sends input.
/// </summary>
public sealed class DevToolsPage : IAsyncDisposable
{
    private static readonly ScreencastOptions NoScreencast = new(0, 0);

    private readonly DevToolsConnection _connection;

    private byte[] _frame = [];

    private byte[] _scratch = [];

    private ScreencastState _screencast = new(NoScreencast, null, ScreencastRate.Parked);

    private TaskCompletionSource? _load;

    private readonly Channel<BlockedRequest> _blocked = Channel.CreateBounded<BlockedRequest>(new BoundedChannelOptions(256) { FullMode = BoundedChannelFullMode.DropOldest });

    private string? _userAgent;

    private ImmutableHashSet<string>? _allowed;

    private int _gone;

    private readonly TaskCompletionSource _lost = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal DevToolsPage(DevToolsConnection connection, string? session, DevToolsPage? owner = null, string? target = null, string? context = null)
    {
        _connection = connection;
        Session = session;
        SessionUtf8 = session is null ? [] : Encoding.UTF8.GetBytes(session);
        Owner = owner ?? this;
        Target = target;
        Context = context;
    }

    /// <summary>The session's id on a browser's connection; none on the page's own endpoint.</summary>
    public string? Session { get; }

    /// <summary>The screencast's current rate.</summary>
    public ScreencastRate Rate => Volatile.Read(ref _screencast).Rate;

    /// <summary>Whether the page closed or its session detached: every command fails with <c>target-gone</c>.</summary>
    public bool Gone => Volatile.Read(ref _gone) == 1;

    /// <summary>Completes when the page closed or its session detached, once its pending commands failed.</summary>
    internal Task Lost => _lost.Task;

    /// <summary>How many frames were dropped because the sink threw on them; each was still acknowledged.</summary>
    public int FramesDropped { get; private set; }

    internal byte[] SessionUtf8 { get; }

    /// <summary>The page whose allowed origins this session keeps: itself, or the page that opened or embeds its target.</summary>
    internal DevToolsPage Owner { get; }

    internal string? Target { get; }

    internal string? Context { get; }

    internal bool Restricted => Volatile.Read(ref _allowed) is not null;

    /// <summary>Opens a page's own DevTools endpoint, as a tool in another process attaches to a target it was handed.</summary>
    public static async Task<DevToolsPage> ConnectAsync(Uri endpoint, CancellationToken cancellationToken)
    {
        var connection = await DevToolsConnection.ConnectAsync(endpoint, ownsPage: true, cancellationToken);
        var page = connection.Root!;
        await page.SendAsync("Page.enable", null, cancellationToken);
        return page;
    }

    /// <summary>Navigates to <paramref name="url"/> and answers once its <c>load</c> event fired and its fonts are ready.</summary>
    public async Task NavigateAsync(Uri url, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        var load = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Volatile.Write(ref _load, load);
        if (Gone)
        {
            load.TrySetException(new DevToolsException(DevToolsException.TargetGone, "The page is gone."));
        }

        var navigated = await SendAsync("Page.navigate", json => json.WriteString("url"u8, url.AbsoluteUri), cancellationToken);
        if (navigated.TryGetProperty("errorText", out var error) && error.GetString() is { Length: > 0 } text)
        {
            throw new DevToolsException(DevToolsException.ProtocolError, $"{url} did not load: {text}");
        }

        await load.Task.WaitAsync(cancellationToken);
        await EvaluateAsync("document.fonts.ready.then(() => true)", cancellationToken);
    }

    /// <summary>Evaluates <paramref name="expression"/> in the page, awaiting a promise it returns, and answers its value.</summary>
    public async Task<JsonElement> EvaluateAsync(string expression, CancellationToken cancellationToken)
    {
        var answer = await SendAsync("Runtime.evaluate", json =>
        {
            json.WriteString("expression"u8, expression);
            json.WriteBoolean("awaitPromise"u8, true);
            json.WriteBoolean("returnByValue"u8, true);
        }, cancellationToken);
        if (answer.TryGetProperty("exceptionDetails", out var exception))
        {
            throw new DevToolsException(DevToolsException.ProtocolError, $"{expression} threw: {exception}");
        }

        return answer.GetProperty("result").TryGetProperty("value", out var value) ? value : default;
    }

    /// <summary>Lays the page out at <paramref name="width"/> × <paramref name="height"/> CSS pixels and <paramref name="scale"/> device pixels per CSS pixel.</summary>
    public Task SetViewportAsync(int width, int height, double scale, CancellationToken cancellationToken) =>
        SetDeviceMetricsAsync(width, height, scale, mobile: false, cancellationToken);

    /// <summary>
    /// Emulates <paramref name="device"/>: its size, scale, mobile viewport, touch and user agent, each set explicitly, so
    /// a page switches between a phone and a desktop; a page that never had a user agent override is not sent one.
    /// </summary>
    public async Task EmulateAsync(DeviceEmulation device, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(device.Width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(device.Height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(device.Scale);
        await SetDeviceMetricsAsync(device.Width, device.Height, device.Scale, device.Mobile, cancellationToken);
        await SetTouchAsync(device.Touch, cancellationToken);
        if (device.UserAgent is not null || Volatile.Read(ref _userAgent) is not null)
        {
            await SendAsync("Emulation.setUserAgentOverride", json => json.WriteString("userAgent"u8, device.UserAgent ?? string.Empty), cancellationToken);
            Volatile.Write(ref _userAgent, device.UserAgent);
        }
    }

    /// <summary>The requests the page's allowed origins refused, in order; the oldest are dropped past 256 unread.</summary>
    public ChannelReader<BlockedRequest> Blocked => _blocked.Reader;

    /// <summary>
    /// Lets the page reach <paramref name="origins"/> only: every <c>http</c> or <c>https</c> request to another origin, a
    /// navigation as much as a subresource, fails with <c>net::ERR_BLOCKED_BY_CLIENT</c> and is reported on
    /// <see cref="Blocked"/>. The app's own origin is allowed only when it is listed; a target opened with
    /// <see cref="Browser.TargetOptions.AllowedOrigins"/> lists it itself. The targets the page starts keep the same list
    /// from their first request: its out-of-process iframes and dedicated workers, and, on a browser's connection, the
    /// popups it opens (<c>window.open</c>, <c>target=_blank</c>) and the service and shared workers of its browser context, their
    /// refusals reported on this page's <see cref="Blocked"/>. WebSocket connections are not paused, since Chromium does not
    /// send them through <c>Fetch</c>, and a page connected through its own endpoint (<see cref="ConnectAsync"/>) cannot see
    /// its popups or its service and shared workers, which only a browser's connection attaches.
    /// </summary>
    public async Task AllowOriginsAsync(IEnumerable<Uri> origins, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(origins);
        Volatile.Write(ref _allowed, origins.Select(Origin).ToImmutableHashSet(StringComparer.Ordinal));
        await SendAsync("Fetch.enable", FetchEverything, cancellationToken);
        await SendAsync("Target.setAutoAttach", AutoAttach, cancellationToken);
        if (Session is not null)
        {
            await _connection.AttachEveryTargetAsync(cancellationToken);
        }
    }

    /// <summary>Pauses every request at the request stage, so <see cref="OnRequestPaused"/> decides on each.</summary>
    internal static void FetchEverything(Utf8JsonWriter json)
    {
        json.WriteStartArray("patterns"u8);
        json.WriteStartObject();
        json.WriteString("urlPattern"u8, "*");
        json.WriteString("requestStage"u8, "Request");
        json.WriteEndObject();
        json.WriteEndArray();
    }

    /// <summary>Attaches the targets a session starts as flattened sessions, each paused until it is resumed.</summary>
    internal static void AutoAttach(Utf8JsonWriter json)
    {
        json.WriteBoolean("autoAttach"u8, true);
        json.WriteBoolean("waitForDebuggerOnStart"u8, true);
        json.WriteBoolean("flatten"u8, true);
    }

    /// <summary>Lets the page reach every origin again, as a page that was never restricted.</summary>
    public async Task AllowEveryOriginAsync(CancellationToken cancellationToken)
    {
        Volatile.Write(ref _allowed, null);
        await SendAsync("Fetch.disable", null, cancellationToken);
    }

    /// <summary>Emulates <c>prefers-color-scheme</c>: <c>light</c> or <c>dark</c>.</summary>
    public Task SetColorSchemeAsync(string scheme, CancellationToken cancellationToken) =>
        SendAsync("Emulation.setEmulatedMedia", json =>
        {
            json.WriteStartArray("features"u8);
            json.WriteStartObject();
            json.WriteString("name"u8, "prefers-color-scheme");
            json.WriteString("value"u8, scheme);
            json.WriteEndObject();
            json.WriteEndArray();
        }, cancellationToken);

    /// <summary>Sends <paramref name="headers"/> with every request the page makes.</summary>
    public async Task SetHeadersAsync(IReadOnlyDictionary<string, string> headers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(headers);
        await SendAsync("Network.enable", null, cancellationToken);
        await SendAsync("Network.setExtraHTTPHeaders", json =>
        {
            json.WriteStartObject("headers"u8);
            foreach (var (name, value) in headers)
            {
                json.WriteString(name, value);
            }

            json.WriteEndObject();
        }, cancellationToken);
    }

    /// <summary>Runs <paramref name="script"/> in every document the page loads, before the document's own scripts.</summary>
    public Task AddStartScriptAsync(string script, CancellationToken cancellationToken) =>
        SendAsync("Page.addScriptToEvaluateOnNewDocument", json => json.WriteString("source"u8, script), cancellationToken);

    /// <summary>Turns touch events on, so <see cref="TouchAsync"/> reaches the page's touch listeners.</summary>
    public Task SetTouchAsync(bool enabled, CancellationToken cancellationToken) =>
        SendAsync("Emulation.setTouchEmulationEnabled", json =>
        {
            json.WriteBoolean("enabled"u8, enabled);
            json.WriteNumber("maxTouchPoints"u8, 1);
        }, cancellationToken);

    /// <summary>An exact capture of the viewport as a PNG, at the viewport's size times its device scale.</summary>
    public async Task<byte[]> CaptureAsync(CancellationToken cancellationToken)
    {
        var answer = await SendAsync("Page.captureScreenshot", json => json.WriteString("format"u8, "png"), cancellationToken);
        return answer.GetProperty("data").GetBytesFromBase64();
    }

    /// <summary>
    /// The page's layout tree: every element of its main document in document order, with its box and its place in the
    /// XAML (<see cref="LayoutNode"/>), from <c>DOMSnapshot.captureSnapshot</c>.
    /// </summary>
    public async Task<ImmutableArray<LayoutNode>> LayoutAsync(CancellationToken cancellationToken) =>
        LayoutTrees.Read(await SendAsync("DOMSnapshot.captureSnapshot", static json =>
        {
            json.WriteStartArray("computedStyles"u8);
            json.WriteEndArray();
        }, cancellationToken));

    /// <summary>Starts streaming frames to <paramref name="sink"/> at <paramref name="options"/>'s size, live.</summary>
    public async Task StartScreencastAsync(ScreencastOptions options, IScreencastSink sink, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(sink);
        Volatile.Write(ref _screencast, new ScreencastState(options, sink, ScreencastRate.Parked));
        await SetRateAsync(ScreencastRate.Live, cancellationToken);
    }

    /// <summary>
    /// Streams every frame (<see cref="ScreencastRate.Live"/>), every sixth (<see cref="ScreencastRate.Throttled"/>), or none
    /// (<see cref="ScreencastRate.Parked"/>); a rate the screencast already has sends nothing. A running screencast is
    /// stopped before it starts at another rate, since Chromium refuses <c>Page.startScreencast</c> while one is active.
    /// </summary>
    public async Task SetRateAsync(ScreencastRate rate, CancellationToken cancellationToken)
    {
        var current = Volatile.Read(ref _screencast);
        if (current.Rate == rate)
        {
            return;
        }

        Volatile.Write(ref _screencast, current with { Rate = rate });
        if (current.Rate != ScreencastRate.Parked)
        {
            await SendAsync("Page.stopScreencast", null, cancellationToken);
        }

        if (rate == ScreencastRate.Parked)
        {
            return;
        }

        var options = current.Options;
        await SendAsync("Page.startScreencast", json =>
        {
            json.WriteString("format"u8, "jpeg");
            json.WriteNumber("quality"u8, options.Quality);
            json.WriteNumber("maxWidth"u8, options.MaxWidth);
            json.WriteNumber("maxHeight"u8, options.MaxHeight);
            json.WriteNumber("everyNthFrame"u8, rate == ScreencastRate.Live ? 1 : 6);
            json.WriteNumber("maxFramesInFlight"u8, 1);
        }, cancellationToken);
    }

    /// <summary>A pointer or wheel event (<c>Input.dispatchMouseEvent</c>).</summary>
    public Task PointerAsync(PointerInput input, CancellationToken cancellationToken) =>
        SendAsync("Input.dispatchMouseEvent", json =>
        {
            json.WriteString("type"u8, input.Action switch
            {
                PointerAction.Pressed => "mousePressed",
                PointerAction.Released => "mouseReleased",
                PointerAction.Wheel => "mouseWheel",
                _ => "mouseMoved",
            });
            json.WriteNumber("x"u8, input.X);
            json.WriteNumber("y"u8, input.Y);
            json.WriteString("button"u8, input.Button switch
            {
                PointerButton.Left => "left",
                PointerButton.Middle => "middle",
                PointerButton.Right => "right",
                _ => "none",
            });
            json.WriteNumber("clickCount"u8, input.ClickCount);
            json.WriteNumber("deltaX"u8, input.DeltaX);
            json.WriteNumber("deltaY"u8, input.DeltaY);
            json.WriteNumber("modifiers"u8, input.Modifiers);
        }, cancellationToken);

    /// <summary>Moves to the point and clicks it with the left button.</summary>
    public async Task ClickAsync(double x, double y, CancellationToken cancellationToken)
    {
        await PointerAsync(new PointerInput(PointerAction.Moved, x, y), cancellationToken);
        await PointerAsync(new PointerInput(PointerAction.Pressed, x, y, PointerButton.Left, 1), cancellationToken);
        await PointerAsync(new PointerInput(PointerAction.Released, x, y, PointerButton.Left, 1), cancellationToken);
    }

    /// <summary>A touch with one point (<c>Input.dispatchTouchEvent</c>); an end or a cancel lifts every point.</summary>
    public Task TouchAsync(TouchAction action, double x, double y, CancellationToken cancellationToken) =>
        SendAsync("Input.dispatchTouchEvent", json =>
        {
            json.WriteString("type"u8, action switch
            {
                TouchAction.Move => "touchMove",
                TouchAction.End => "touchEnd",
                TouchAction.Cancel => "touchCancel",
                _ => "touchStart",
            });
            json.WriteStartArray("touchPoints"u8);
            if (action is TouchAction.Start or TouchAction.Move)
            {
                json.WriteStartObject();
                json.WriteNumber("x"u8, x);
                json.WriteNumber("y"u8, y);
                json.WriteEndObject();
            }

            json.WriteEndArray();
        }, cancellationToken);

    /// <summary>A key going down or up (<c>Input.dispatchKeyEvent</c>).</summary>
    public Task KeyAsync(KeyInput input, CancellationToken cancellationToken) =>
        SendAsync("Input.dispatchKeyEvent", json =>
        {
            json.WriteString("type"u8, input.Down ? (input.Text is null ? "rawKeyDown" : "keyDown") : "keyUp");
            json.WriteString("key"u8, input.Key);
            json.WriteString("code"u8, input.Code);
            json.WriteNumber("windowsVirtualKeyCode"u8, input.VirtualKeyCode);
            if (input.Text is { } text)
            {
                json.WriteString("text"u8, text);
            }

            json.WriteNumber("modifiers"u8, input.Modifiers);
        }, cancellationToken);

    /// <summary>Presses and releases a key named as <c>KeyboardEvent.key</c> names it: Enter, Tab, Backspace, Escape, Delete or an arrow.</summary>
    public async Task PressAsync(string key, CancellationToken cancellationToken)
    {
        var (code, virtualKey, text) = key switch
        {
            "Enter" => ("Enter", 13, "\r"),
            "Tab" => ("Tab", 9, null),
            "Backspace" => ("Backspace", 8, null),
            "Escape" => ("Escape", 27, null),
            "Delete" => ("Delete", 46, null),
            "ArrowLeft" => ("ArrowLeft", 37, null),
            "ArrowUp" => ("ArrowUp", 38, null),
            "ArrowRight" => ("ArrowRight", 39, null),
            "ArrowDown" => ("ArrowDown", 40, null),
            _ => throw new ArgumentOutOfRangeException(nameof(key), key, "A key PressAsync knows: Enter, Tab, Backspace, Escape, Delete or an arrow."),
        };
        await KeyAsync(new KeyInput(true, key, code, virtualKey, text), cancellationToken);
        await KeyAsync(new KeyInput(false, key, code, virtualKey), cancellationToken);
    }

    /// <summary>Types <paramref name="text"/> into the focused element (<c>Input.insertText</c>).</summary>
    public Task InsertTextAsync(string text, CancellationToken cancellationToken) =>
        SendAsync("Input.insertText", json => json.WriteString("text"u8, text), cancellationToken);

    /// <summary>Sends any command on the page's session and answers its result.</summary>
    public Task<JsonElement> SendAsync(string method, Action<Utf8JsonWriter>? parameters, CancellationToken cancellationToken) =>
        _connection.SendAsync(this, method, parameters, cancellationToken);

    /// <summary>Closes the page's own connection; a session of a browser's connection ends with its target.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_connection.Root == this)
        {
            await _connection.DisposeAsync();
        }

        if (_frame.Length > 0)
        {
            ArrayPool<byte>.Shared.Return(_frame);
            _frame = [];
        }
    }

    internal void OnScreencastFrame(ReadOnlySpan<byte> parameters)
    {
        var screencast = Volatile.Read(ref _screencast);
        if (screencast.Sink is not { } sink || screencast.Rate == ScreencastRate.Parked
            || !ScreencastFrames.TryRead(parameters, ref _frame, ref _scratch, out var length, out var metadata, out var frame))
        {
            return;
        }

        try
        {
            sink.Frame(_frame.AsSpan(0, length), metadata);
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            FramesDropped++;
        }

        _connection.Acknowledge(SessionUtf8, frame);
    }

    internal void OnRequestPaused(ReadOnlySpan<byte> parameters)
    {
        using var paused = JsonDocument.Parse(parameters.ToArray());
        var root = paused.RootElement;
        var id = root.GetProperty("requestId").GetString();
        var url = root.GetProperty("request").GetProperty("url").GetString() ?? string.Empty;
        var allowed = Volatile.Read(ref Owner._allowed);
        var parsed = Uri.TryCreate(url, UriKind.Absolute, out var uri);
        if (allowed is null || parsed && (uri!.Scheme is not ("http" or "https") || allowed.Contains(Origin(uri))))
        {
            _connection.Post(this, "Fetch.continueRequest", json => json.WriteString("requestId"u8, id));
            return;
        }

        var type = root.TryGetProperty("resourceType", out var named) ? named.GetString() ?? "Other" : "Other";
        Owner._blocked.Writer.TryWrite(new BlockedRequest(url, parsed ? Origin(uri!) : string.Empty, type));
        _connection.Post(this, "Fetch.failRequest", json =>
        {
            json.WriteString("requestId"u8, id);
            json.WriteString("errorReason"u8, "BlockedByClient");
        });
    }

    internal void Loaded() => Volatile.Read(ref _load)?.TrySetResult();

    internal void Lose()
    {
        if (Interlocked.Exchange(ref _gone, 1) == 1)
        {
            return;
        }

        Volatile.Read(ref _load)?.TrySetException(new DevToolsException(DevToolsException.TargetGone, "The page closed before it loaded."));
        _connection.Lost(this);
        _lost.TrySetResult();
    }

    private Task<JsonElement> SetDeviceMetricsAsync(int width, int height, double scale, bool mobile, CancellationToken cancellationToken) =>
        SendAsync("Emulation.setDeviceMetricsOverride", json =>
        {
            json.WriteNumber("width"u8, width);
            json.WriteNumber("height"u8, height);
            json.WriteNumber("deviceScaleFactor"u8, scale);
            json.WriteBoolean("mobile"u8, mobile);
        }, cancellationToken);

    private static string Origin(Uri uri) => uri.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped);

    private sealed record ScreencastState(ScreencastOptions Options, IScreencastSink? Sink, ScreencastRate Rate);
}
