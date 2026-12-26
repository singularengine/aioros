using System.Buffers;
using System.IO.Compression;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aioros.Targets.Ssr.Live;

public static class LiveUpdates
{
    private static readonly byte[] DataPrefix = "data: "u8.ToArray();

    public static ReadOnlyMemory<byte> Connected { get; } = ": connected\n\n"u8.ToArray();

    /// <summary>The comment a quiet stream sends at each heartbeat, which EventSource ignores.</summary>
    public static ReadOnlyMemory<byte> KeepAlive { get; } = ": keep-alive\n\n"u8.ToArray();

    /// <summary>The event that carries the regions of the views a live refresh changed.</summary>
    public const string ViewsEvent = "views";

    /// <summary>The event that opens a page's stream with the connection's name, which the page's posts send to act on its models.</summary>
    public const string ConnectionEvent = "connection";

    /// <summary>
    /// Streams a live page to one connection: when the page's model changes, and when a data key one of its loaders read is
    /// invalidated (<see cref="DataVersions"/>, from a command or a background service), as Turbo 8 refreshes a page on a
    /// broadcast and SvelteKit's <c>invalidate(key)</c> reruns the loads that depend on it. An invalidation reruns only the
    /// loaders that read its keys, each in a new scope with the connection's own user and access rules (Phoenix LiveView
    /// renders per connection); views refreshed alone are sent as their regions (<see cref="ViewsEvent"/>), anything else
    /// as the page's body or, for a script that knows the plan, its dynamics. The connection's models are its own and its
    /// page's posts that name it act on them (<see cref="LiveStates"/>), as a LiveView's events reach its socket's process.
    /// A stream that has sent nothing for <see cref="Hosting.SsrOptions.LiveHeartbeat"/> sends <see cref="KeepAlive"/>.
    /// Woken, it renders once the engine's requests have drained (<see cref="IEngineDrain"/>), so what other visitors'
    /// posts queued with them change reaches it in one push, as React batches the updates of one task into one render.
    /// </summary>
    public static async Task StreamAsync(HttpContext http, PageDefinition page, PageHandler handler)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(handler);
        var theme = Themes.ThemeSwitch.Of(http);
        var thread = handler.ModelThread(page, theme);
        var loaded = await handler.LoadAsync(http, page, theme);
        if (loaded.Models.IsDefault || loaded.Models.Length <= page.Layouts.Length)
        {
            http.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        using var ended = Ended(http);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ended.Token);
        using var connection = new LiveConnection(http, page, handler, loaded, thread);
        using var heartbeat = Heartbeat.For(http);
        var name = handler.Live.Open(http, page, connection);
        var following = connection.FollowAsync(stop.Token);
        connection.CatchUp();
        http.Response.ContentType = "text/event-stream";
        http.Response.Headers.CacheControl = "no-cache";
        var output = Output(http);
        var bus = http.RequestServices.GetService<Aioros.Events.IEventBus>();
        var opened = new LivePageOpened(connection.Address, connection.Model, http.User);
        try
        {
            if (bus is not null)
            {
                await bus.PublishAsync(opened, ended.Token);
            }

            await SendAsync(output, Opening(name), ended.Token);
            connection.FollowStreams();
            var drain = http.RequestServices.GetService<IEngineDrain>();
            while (await SignaledAsync(connection.Signals.Reader, output, heartbeat, ended.Token))
            {
                if (drain is not null)
                {
                    await drain.DrainedAsync(ended.Token);
                }

                if (!await RefreshAsync(http, connection, output, heartbeat, ended.Token))
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (ended.IsCancellationRequested || http.RequestAborted.IsCancellationRequested)
        {
            await stop.CancelAsync();
        }
        finally
        {
            handler.Live.Close(name);
            if (bus is not null)
            {
                await bus.PublishAsync(new LivePageClosed(opened.Path, opened.Model, opened.User), CancellationToken.None);
            }

            await stop.CancelAsync();
            await following;
            if (output != http.Response.Body)
            {
                await output.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// Ends when the request is aborted or the app starts stopping, so an open stream never holds a restart or a deploy
    /// for the host's shutdown timeout (the installed app's <see cref="LiveKeys"/> stream does the same).
    /// </summary>
    public static CancellationTokenSource Ended(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        var stopping = http.RequestServices.GetService<IHostApplicationLifetime>()?.ApplicationStopping ?? CancellationToken.None;
        return CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, stopping);
    }

    /// <summary>The stream's opening: the connection comment and the event naming the connection, which the script sends with the page's posts (<see cref="LiveStates"/>).</summary>
    private static ReadOnlyMemory<byte> Opening(string name)
    {
        var writer = new ArrayBufferWriter<byte>();
        writer.Write(Connected.Span);
        Event(writer, System.Text.Encoding.ASCII.GetBytes(name), ConnectionEvent);
        return writer.WrittenMemory;
    }

    /// <summary>
    /// Writes an event: its name, then each line of its data as a <c>data:</c> line of its own, a line ending at a carriage
    /// return as well as a line feed, as the event stream's parser reads one, so no text in the data reads as a field (SSR-499).
    /// </summary>
    public static void Event(IBufferWriter<byte> writer, ReadOnlySpan<byte> data, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(writer);
        if (name is not null)
        {
            writer.Write("event: "u8);
            var span = writer.GetSpan(System.Text.Encoding.UTF8.GetMaxByteCount(name.Length));
            writer.Advance(System.Text.Encoding.UTF8.GetBytes(name, span));
            writer.Write("\n"u8);
        }

        var rest = data;
        while (true)
        {
            var end = rest.IndexOfAny((byte)'\r', (byte)'\n');
            writer.Write(DataPrefix);
            writer.Write(end < 0 ? rest : rest[..end]);
            writer.Write("\n"u8);
            if (end < 0)
            {
                break;
            }

            rest = rest[(end + (rest[end] == '\r' && end + 1 < rest.Length && rest[end + 1] == '\n' ? 2 : 1))..];
        }

        writer.Write("\n"u8);
    }

    private static Stream Output(HttpContext http)
    {
        if (http.Request.PathBase.HasValue || !http.Request.Headers.AcceptEncoding.ToString().Contains("gzip", StringComparison.OrdinalIgnoreCase))
        {
            return http.Response.Body;
        }

        http.Response.Headers.ContentEncoding = "gzip";
        return new GZipStream(new EventBuffer(http.Response.Body), CompressionLevel.Fastest, leaveOpen: false);
    }

    private static async Task SendAsync(Stream output, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        await output.WriteAsync(bytes, cancellationToken);
        await output.FlushAsync(cancellationToken);
    }

    /// <summary>Answers a signal: the posts that wait, then the refresh, sent when it changed something; false when the page is gone.</summary>
    private static async Task<bool> RefreshAsync(HttpContext http, LiveConnection connection, Stream output, Heartbeat heartbeat, CancellationToken cancellationToken)
    {
        if (!await connection.UpdateAsync())
        {
            return false;
        }

        await SettleAsync(http);
        using var message = new PooledBuffer();
        if (await connection.MessageAsync(message))
        {
            await SendAsync(output, message.WrittenMemory, cancellationToken);
            heartbeat.Sent();
        }

        return true;
    }

    /// <summary>Takes the connection's next signal, sending <see cref="KeepAlive"/> each time the heartbeat is due while it waits; false once the signals end.</summary>
    private static async Task<bool> SignaledAsync(System.Threading.Channels.ChannelReader<bool> signals, Stream output, Heartbeat heartbeat, CancellationToken cancellationToken)
    {
        while (!signals.TryRead(out _))
        {
            using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, heartbeat.Quiet);
            try
            {
                if (!await signals.WaitToReadAsync(waiting.Token))
                {
                    return false;
                }
            }
            catch (OperationCanceledException) when (heartbeat.Due && !cancellationToken.IsCancellationRequested)
            {
                await SendAsync(output, KeepAlive, cancellationToken);
                heartbeat.Sent();
            }
        }

        return true;
    }

    private static async Task SettleAsync(HttpContext http)
    {
        if (http.RequestServices.GetService(typeof(IUiThread)) is IUiThread ui)
        {
            await ui.InvokeAsync(static () => { }, http.RequestAborted);
        }
    }
}
