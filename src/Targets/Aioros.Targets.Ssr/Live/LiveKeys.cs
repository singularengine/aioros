using System.Collections.Immutable;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Pages;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aioros.Targets.Ssr.Live;

/// <summary>
/// <c>GET /_live?keys=…</c>: the installed app's one stream of the data keys its live page's views read, as a long-lived
/// <c>X-Aioros-Revalidate</c>. It sends the names of the keys it was asked for when they are invalidated, so the app
/// refetches them through <c>/_data</c>, an ordinary authorized request where sign-out, revocation and access rules apply
/// (React Router's <c>useRevalidator</c> on a socket message, Turbo 8's refresh signal, htmx <c>hx-trigger="sse:…"</c>).
/// Within <see cref="SsrOptions.LiveWindow"/> it gathers invalidations into one event, as Ably conflates a channel's
/// messages. A stream that names its page and views (<see cref="LiveData"/>) also gets a small view's new answer before
/// the keys, so the app does not refetch it, or, when only its text grew, the appended part alone. The stream opens with
/// the server's epoch (<see cref="DataVersions.Epoch"/>), which each delta names. A stream that has sent nothing for <see cref="SsrOptions.LiveHeartbeat"/>
/// sends a <see cref="RemoteLiveKeys.PingEvent"/>, which the app ignores. A stream that names a live page announces it on
/// the app's event bus with its user while it is open (<see cref="LivePageOpened"/>), as a browser's stream does. A stream
/// that names the data clock its page was read at (<see cref="RemoteLiveKeys.ReadQuery"/>) gets at once the keys it watches
/// that were invalidated since, every one when the clock is of another process or cannot be read, as a browser's stream
/// catches up with its page's stamp (<see cref="LiveStamps"/>); an invalidation the stream's watch hands over that was
/// already counted then is not sent again. It watches only the keys it names with their seals (<c>seals=</c>, in the same
/// order), which the data answers give for the user (<see cref="KeySeals"/>), and answers <c>409</c> when it names none, as
/// after the server restarted with a new key, so the app reads its data again and opens the stream with the new seals.
/// </summary>
public static class LiveKeys
{
    public const string Path = RemoteLiveKeys.Path;

    private static readonly Task<bool> Never = new TaskCompletionSource<bool>().Task;

    public static IEndpointRouteBuilder MapLiveKeys(this IEndpointRouteBuilder endpoints, IEnumerable<PageDefinition>? pages = null)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var known = LivePages.Of(pages ?? []);
        var held = new HeldAnswers(endpoints.ServiceProvider.GetService<SsrOptions>()?.LiveHeldBytes ?? SsrOptions.DefaultLiveHeldBytes);
        endpoints.MapGet(Path, (HttpContext http) => Stream(http, known, held));
        return endpoints;
    }

    private static IResult Stream(HttpContext http, LivePages pages, HeldAnswers held)
    {
        var query = http.Request.QueryString.Value;
        var named = LiveData.Parameters(query, "keys").FirstOrDefault() is { Length: > 0 } listed ? listed.Split(',') : [];
        if (named.Length == 0 || named.Length > RemoteLiveKeys.MaxKeys || KeySeals.For(http) is not { } seals)
        {
            return TypedResults.BadRequest();
        }

        var keys = Sealed(named, LiveData.Parameters(query, RemoteLiveKeys.SealsQuery).FirstOrDefault()?.Split(',') ?? [], seals);
        if (keys.IsEmpty)
        {
            return TypedResults.Conflict();
        }

        var versions = seals.Versions;

        var options = http.RequestServices.GetService<SsrOptions>();
        var window = new LiveWindow(options?.LiveWindow ?? TimeSpan.Zero, http.RequestServices.GetService<TimeProvider>() ?? TimeProvider.System);
        var data = LiveData.For(http, pages, query, options?.LiveDataBytes ?? SsrOptions.DefaultLiveDataBytes, (versions, held, keys));
        var stopping = http.RequestServices.GetService<IHostApplicationLifetime>()?.ApplicationStopping ?? CancellationToken.None;
        var presence = Presence(http, pages, query);
        var read = LiveData.Parameters(query, RemoteLiveKeys.ReadQuery).FirstOrDefault() is { } sent ? Uri.UnescapeDataString(sent) : null;
        var events = EventsAsync(new Watched(versions, keys, read), data, window, Heartbeat.For(http), http.RequestAborted, stopping);
        return TypedResults.ServerSentEvents(presence is { } announced ? AnnouncedAsync(events, announced, http.RequestAborted) : events);
    }

    /// <summary>The keys the stream names with their seals for its user, in the same order; a key without its seal is not watched.</summary>
    private static ImmutableHashSet<string> Sealed(string[] named, string[] sent, KeySeals seals) =>
        named.Select(static (key, index) => (Key: Uri.UnescapeDataString(key), Index: index))
            .Where(key => key.Index < sent.Length && seals.Opens(key.Key, sent[key.Index]))
            .Select(static key => key.Key)
            .ToImmutableHashSet(StringComparer.Ordinal);

    /// <summary>
    /// The live page the stream names (<c>page=</c>), announced with the stream's user: the installed app's view model lives
    /// in its own process, so the server has none to announce; none when the stream names no live page the app has.
    /// </summary>
    private static (LivePageOpened Opened, Aioros.Events.IEventBus Bus)? Presence(HttpContext http, LivePages pages, string? query)
    {
        if (http.RequestServices.GetService<Aioros.Events.IEventBus>() is not { } bus || LiveData.Parameters(query, "page").FirstOrDefault() is not { Length: > 0 } named)
        {
            return null;
        }

        var target = Uri.UnescapeDataString(named);
        var path = target.Split('?', 2)[0];
        return pages.Match(path) is { Page.Live: true } ? (new LivePageOpened(path, null, http.User), bus) : null;
    }

    private static async IAsyncEnumerable<SseItem<string>> AnnouncedAsync(IAsyncEnumerable<SseItem<string>> events, (LivePageOpened Opened, Aioros.Events.IEventBus Bus) presence, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var (opened, bus) = presence;
        await bus.PublishAsync(opened, cancellationToken).ConfigureAwait(false);
        try
        {
            await foreach (var item in events.WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                yield return item;
            }
        }
        finally
        {
            await bus.PublishAsync(new LivePageClosed(opened.Path, null, opened.User), CancellationToken.None).ConfigureAwait(false);
        }
    }

    private static async IAsyncEnumerable<SseItem<string>> EventsAsync(Watched watched, LiveData? data, LiveWindow window, Heartbeat heartbeat, CancellationToken aborted, CancellationToken stopping, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var _ = heartbeat;
        using var owned = data;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(aborted, stopping, cancellationToken);
        var (versions, keys, read) = watched;
        await using var invalidations = versions.WatchAsync(stop.Token).GetAsyncEnumerator(CancellationToken.None);
        var caught = read is null ? (long?)null : versions.Clock;
        var behind = read is null ? [] : keys.Where(key => !versions.Current(read, [key])).ToImmutableHashSet(StringComparer.Ordinal);
        yield return new SseItem<string>(versions.Epoch, RemoteLiveKeys.OpenEvent);
        await foreach (var item in SentAsync(new Invalidation(behind, false), keys, data, heartbeat, stop.Token).ConfigureAwait(false))
        {
            yield return item;
        }

        await foreach (var invalidation in GatheredAsync(invalidations, window, heartbeat, stop.Token).ConfigureAwait(false))
        {
            if (invalidation is null)
            {
                heartbeat.Sent();
                yield return new SseItem<string>(string.Empty, RemoteLiveKeys.PingEvent);
                continue;
            }

            if (invalidation.At <= caught)
            {
                continue;
            }

            await foreach (var item in SentAsync(invalidation, keys, data, heartbeat, stop.Token).ConfigureAwait(false))
            {
                yield return item;
            }
        }
    }

    /// <summary>The events of one invalidation: the small views' answers, then the watched keys it names; nothing when it names none.</summary>
    private static async IAsyncEnumerable<SseItem<string>> SentAsync(Invalidation invalidation, ImmutableHashSet<string> keys, LiveData? data, Heartbeat heartbeat, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var named = invalidation.All ? keys : keys.Intersect(invalidation.Keys);
        if (named.IsEmpty)
        {
            yield break;
        }

        if (data is not null)
        {
            await foreach (var answer in data.AnswersAsync(invalidation, cancellationToken).ConfigureAwait(false))
            {
                yield return answer;
            }
        }

        heartbeat.Sent();
        yield return new SseItem<string>(string.Join(',', named.Order(StringComparer.Ordinal).Select(Uri.EscapeDataString)), RemoteLiveKeys.KeysEvent);
    }

    /// <summary>
    /// The invalidations to send, each window's gathered into one, and <see langword="null"/> when the heartbeat is due. In a
    /// window the stream does not read: the invalidations meanwhile wait in its watch, which hands them over together.
    /// </summary>
    private static async IAsyncEnumerable<Invalidation?> GatheredAsync(IAsyncEnumerator<Invalidation> invalidations, LiveWindow window, Heartbeat heartbeat, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var next = invalidations.MoveNextAsync().AsTask();
        Invalidation? pending = null;
        Task? closes = null;
        while (true)
        {
            var finished = await Task.WhenAny(next, heartbeat.Beat, closes ?? Never).ConfigureAwait(false);
            if (finished == closes)
            {
                closes = null;
                (pending, next) = await DrainAsync(invalidations, pending!).ConfigureAwait(false);
                yield return pending;
            }
            else if (finished != next && heartbeat.Due)
            {
                yield return null;
            }
            else if (!await next.ConfigureAwait(false))
            {
                yield break;
            }
            else if (window.Gathers)
            {
                (pending, closes, next) = (invalidations.Current, window.ClosesAsync(cancellationToken), Never);
            }
            else
            {
                var current = invalidations.Current;
                next = invalidations.MoveNextAsync().AsTask();
                yield return current;
            }
        }
    }

    /// <summary>The window's invalidation with those that waited in the watch, and the next read.</summary>
    private static async Task<(Invalidation Gathered, Task<bool> Next)> DrainAsync(IAsyncEnumerator<Invalidation> invalidations, Invalidation pending)
    {
        var waiting = invalidations.MoveNextAsync();
        if (!waiting.IsCompleted)
        {
            return (pending, waiting.AsTask());
        }

        return await waiting.ConfigureAwait(false)
            ? (LiveWindow.Merge(pending, invalidations.Current), invalidations.MoveNextAsync().AsTask())
            : (pending, Task.FromResult(false));
    }

    /// <summary>What a stream watches: the app's data versions, the keys it was asked for, and the clock its page was read at.</summary>
    private sealed record Watched(DataVersions Versions, ImmutableHashSet<string> Keys, string? Read);
}
