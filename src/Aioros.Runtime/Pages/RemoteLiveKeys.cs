using System.Collections.Immutable;
using System.Net;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Runtime.SignIn;

namespace Aioros.Runtime.Pages;

/// <summary>
/// The server's <c>GET /_live?keys=…</c> stream for the installed app: <c>keys</c> events whose data is the invalidated
/// keys, each escaped as a URI component and separated by commas, as <c>X-Aioros-Revalidate</c>. When the stream ends,
/// fails or the server answers <c>408</c>, <c>429</c> or <c>5xx</c>, it opens again after the wait
/// <see cref="LiveReconnection"/> says, at least the server's <c>Retry-After</c>, and once it
/// is open again reports everything invalidated, since what changed meanwhile is unknown (Turbo 8's refresh and
/// LiveView's remount on reconnect). A <c>401</c> that remains after the sign-in handler's refresh ends the watch with
/// <see cref="SignInRequiredException"/>; <c>204</c> and any other refusal end it quietly, as the HTML EventSource does.
/// A watch of a page's views names them, so the server may send a small view's new answer with its invalidation
/// (<see cref="DataEvent"/>); the answer waits in <paramref name="results"/> for that invalidation's refresh alone, and is
/// forgotten once it is handled, as TanStack Query takes <c>setQueryData</c> from a socket before it revalidates. When a
/// view's text only grew, the server sends the appended part alone (<see cref="DeltaEvent"/>), which the app applies to
/// the answer it holds when the delta names the epoch the stream opened with and the tag of that answer, and the answer
/// it makes has the tag the delta names; any other delta is dropped with the answer it named, so the invalidation after it
/// asks <c>/_data</c>. A stream that opens again drops the answers held before it. A page's stream opens with the data
/// clock of the page's last answer (<c>_at</c>), so the server sends at once the keys invalidated between that read and
/// the stream's start; a stream that opens again does not send it, since it refreshes everything. Each key goes with the
/// seal the last answer that read it gave (<see cref="SealsQuery"/>), read as the stream opens; a <c>409</c>, which the
/// server answers when it opens none of them, as after it restarted with a new key, reports everything invalidated, so
/// the app reads its data again, and the stream opens again once an answer gave new seals, after the usual wait.
/// </summary>
public sealed class RemoteLiveKeys(HttpClient http, LiveReconnection? reconnection = null, RemoteLoaderResults? results = null) : ILiveKeys
{
    /// <summary>The path of the stream.</summary>
    public const string Path = "/_live";

    /// <summary>The most keys one stream watches.</summary>
    public const int MaxKeys = 256;

    /// <summary>The event that carries invalidated keys.</summary>
    public const string KeysEvent = "keys";

    /// <summary>The event a quiet stream sends at each heartbeat, so a proxy's idle timeout never cuts it; the app ignores it.</summary>
    public const string PingEvent = "ping";

    /// <summary>The event that carries a view's new answer, in <c>/_data</c>'s shape, before the keys that invalidated it.</summary>
    public const string DataEvent = "data";

    /// <summary>The event the stream opens with, once the server watches; its data is the server's epoch (<c>DataVersions.Epoch</c>).</summary>
    public const string OpenEvent = "open";

    /// <summary>
    /// The event that carries a view's text appended since the answer the stream read before, before the keys that
    /// invalidated it: <c>{"epoch","clock","view","base","at","edits":[{"p","o","t"}]}</c> (<see cref="LiveDeltas"/>).
    /// </summary>
    public const string DeltaEvent = "delta";

    private static readonly Invalidation Everything = new(ImmutableHashSet<string>.Empty, true);

    private readonly LiveReconnection _reconnection = reconnection ?? new LiveReconnection(TimeProvider.System);

    /// <summary>The query parameter carrying the data clock the page was read at.</summary>
    public const string ReadQuery = "_at";

    /// <summary>The query parameter carrying the seals of the stream's keys, in the same order (<c>DataVersions.Seal</c>).</summary>
    public const string SealsQuery = "seals";

    public IAsyncEnumerable<Invalidation> WatchAsync(ImmutableArray<string> keys, CancellationToken cancellationToken) => ReadAsync(() => Sealed(keys), null, null, cancellationToken);

    public IAsyncEnumerable<Invalidation> WatchAsync(PageDefinition page, PageRequest request, ImmutableArray<ImmutableArray<string>> keys, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(request);
        var all = PageKeys.All(keys);
        var shown = "&page=" + Uri.EscapeDataString(RemoteLoaderResults.Address(request)[RemoteLoaderResults.Prefix.Length..]);
        var views = results is null ? string.Empty : Views(page, keys);
        var read = results?.TakeRead(RemoteLoaderResults.Address(request)) is { } at ? "&" + ReadQuery + "=" + Uri.EscapeDataString(at) : null;
        return views.Length == 0
            ? ReadAsync(() => Sealed(all) + shown, read, null, cancellationToken)
            : ReadAsync(() => Sealed(all) + shown + views, read, new LiveTarget(page.DataContract, RemoteLoaderResults.Address(request)), cancellationToken);
    }

    /// <summary>The query of a stream for <paramref name="keys"/> with the seals the app holds for them, read as the stream opens; no seals when it holds none.</summary>
    private string Sealed(ImmutableArray<string> keys)
    {
        var seals = keys.Select(key => results?.SealOf(key) ?? string.Empty).ToList();
        return seals.TrueForAll(static seal => seal.Length == 0) ? Address(keys) : Address(keys) + "&" + SealsQuery + "=" + string.Join(',', seals.Select(Uri.EscapeDataString));
    }

    /// <summary>The query of a stream for <paramref name="keys"/>: each key escaped as a URI component, separated by commas.</summary>
    public static string Address(IEnumerable<string> keys) => Path + "?keys=" + string.Join(',', keys.Select(Uri.EscapeDataString));

    /// <summary>The keys an event's data names.</summary>
    public static ImmutableHashSet<string> Parse(string data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.Length == 0 ? [] : [.. data.Split(',').Select(Uri.UnescapeDataString)];
    }

    /// <summary>The views with the keys each read, as the stream's query names them for data events after its page, which the server also announces (<c>LivePageOpened</c>).</summary>
    private static string Views(PageDefinition page, ImmutableArray<ImmutableArray<string>> keys)
    {
        var views = new StringBuilder();
        for (var view = 0; view < page.Views.Length; view++)
        {
            var slot = page.FirstView + view;
            if (page.Views[view] is { List: null, View.Loader: not null } && !keys.IsDefault && slot < keys.Length && !keys[slot].IsDefaultOrEmpty)
            {
                views.Append("&view=").Append(Uri.EscapeDataString(page.Views[view].Key)).Append(':').AppendJoin(',', keys[slot].Select(Uri.EscapeDataString));
            }
        }

        return views.ToString();
    }

    private async IAsyncEnumerable<Invalidation> ReadAsync(Func<string> watched, string? read, LiveTarget? target, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (target is null)
        {
            await foreach (var invalidation in StreamsAsync(watched, read, null, cancellationToken).ConfigureAwait(false))
            {
                yield return invalidation;
            }

            yield break;
        }

        results!.Watch(target.Address);
        try
        {
            await foreach (var invalidation in StreamsAsync(watched, read, target, cancellationToken).ConfigureAwait(false))
            {
                yield return invalidation;
            }
        }
        finally
        {
            results.Unwatch(target.Address);
        }
    }

    private async IAsyncEnumerable<Invalidation> StreamsAsync(Func<string> watched, string? read, LiveTarget? target, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var (attempt, retry, reopening) = (0, (TimeSpan?)null, false);
        while (true)
        {
            var resealed = results?.Resealed;
            var (response, refused, floor, unsealed) = await OpenAsync(new Uri(watched() + (reopening ? null : read), UriKind.Relative), target?.Contract, cancellationToken).ConfigureAwait(false);
            if (refused)
            {
                yield break;
            }

            if (unsealed)
            {
                Reopened(target, true);
                yield return Everything;
                if (resealed is not null)
                {
                    await resealed.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            if (response is not null)
            {
                attempt = 0;
                var interval = new StrongBox<TimeSpan?>(retry);
                await foreach (var invalidation in HandledAsync(EventsAsync(response, reopening, interval, target, cancellationToken), target).WithCancellation(cancellationToken).ConfigureAwait(false))
                {
                    yield return invalidation;
                }

                retry = interval.Value;
            }

            reopening = true;
            await _reconnection.WaitAsync(_reconnection.Delay(attempt++, retry), floor, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Each invalidation, then the answers pushed with it forgotten once its refresh is done, or the watch ends.</summary>
    private async IAsyncEnumerable<Invalidation> HandledAsync(IAsyncEnumerable<Invalidation> invalidations, LiveTarget? target)
    {
        try
        {
            await foreach (var invalidation in invalidations.ConfigureAwait(false))
            {
                yield return invalidation;
                Forget(target);
            }
        }
        finally
        {
            Forget(target);
        }
    }

    private async IAsyncEnumerable<Invalidation> EventsAsync(HttpResponseMessage response, bool reopening, StrongBox<TimeSpan?> retry, LiveTarget? target, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var _ = response;
        await using var stream = await StreamAsync(response, cancellationToken).ConfigureAwait(false);
        var parser = SseParser.Create(stream);
        await using var events = parser.EnumerateAsync(cancellationToken).GetAsyncEnumerator(cancellationToken);
        string? epoch = null;
        while (await NextAsync(events).ConfigureAwait(false))
        {
            if (events.Current.EventType == OpenEvent)
            {
                epoch = events.Current.Data;
                if (Reopened(target, reopening))
                {
                    yield return Everything;
                }
            }
            else if (events.Current.EventType == DeltaEvent && target is not null)
            {
                Apply(target, epoch, events.Current.Data);
            }
            else if (events.Current.EventType == KeysEvent)
            {
                yield return new Invalidation(Parse(events.Current.Data), false);
            }
            else if (events.Current.EventType == DataEvent && target is not null)
            {
                Push(target, events.Current.Data);
            }
        }

        if (parser.ReconnectionInterval > TimeSpan.Zero)
        {
            retry.Value = parser.ReconnectionInterval;
        }
    }

    private void Push(LiveTarget target, string data)
    {
        try
        {
            using var document = JsonDocument.Parse(data);
            if (document.RootElement.TryGetProperty("views", out var views) && views.ValueKind == JsonValueKind.Object)
            {
                foreach (var view in views.EnumerateObject())
                {
                    results!.Push(target.Address, view.Name, view.Value.Clone());
                }
            }
        }
        catch (JsonException)
        {
        }
    }

    /// <summary>Whether the stream opened again after a gap, dropping the answers held for its page before it.</summary>
    private bool Reopened(LiveTarget? target, bool reopening)
    {
        if (reopening && target is not null)
        {
            results!.Drop(target.Address);
        }

        return reopening;
    }

    private void Apply(LiveTarget target, string? epoch, string data)
    {
        try
        {
            using var document = JsonDocument.Parse(data);
            var delta = document.RootElement;
            if (delta.ValueKind != JsonValueKind.Object || Text(delta, "view") is not { } view)
            {
                return;
            }

            if (epoch is not { Length: > 0 } || Text(delta, "epoch") != epoch || Text(delta, "base") is not { } from || Text(delta, "at") is not { } to
                || !delta.TryGetProperty("edits", out var edits))
            {
                results!.Drop(target.Address, view);
                return;
            }

            var clock = delta.TryGetProperty("clock", out var read) && read.ValueKind == JsonValueKind.Number && read.TryGetInt64(out var count) ? count : (long?)null;
            results!.Apply(target.Address, view, new DeltaBase(epoch, clock, from, to), edits);
        }
        catch (JsonException)
        {
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private void Forget(LiveTarget? target)
    {
        if (target is not null)
        {
            results!.Forget(target.Address);
        }
    }

    private async Task<(HttpResponseMessage? Response, bool Refused, TimeSpan Floor, bool Unsealed)> OpenAsync(Uri address, string? contract, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Accept.ParseAdd("text/event-stream");
        if (contract is not null)
        {
            request.Headers.Add(Functions.ServerFunctionGroup.ContractHeader, contract);
        }

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure) when (failure is HttpRequestException or IOException || (failure is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return (null, false, TimeSpan.Zero, false);
        }

        if (response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.NoContent)
        {
            return (response, false, TimeSpan.Zero, false);
        }

        var status = (int)response.StatusCode;
        var floor = _reconnection.RetryAfter(response.Headers.RetryAfter);
        response.Dispose();
        return status switch
        {
            401 => throw new SignInRequiredException("The server asks for a sign-in before it sends the page's live updates."),
            408 or 429 or >= 500 => (null, false, floor, false),
            409 => (null, false, floor, true),
            _ => (null, true, TimeSpan.Zero, false),
        };
    }

    private static async Task<Stream> StreamAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure) when (failure is HttpRequestException or IOException)
        {
            return Stream.Null;
        }
    }

    private static async Task<bool> NextAsync(IAsyncEnumerator<SseItem<string>> events)
    {
        try
        {
            return await events.MoveNextAsync().ConfigureAwait(false);
        }
        catch (Exception failure) when (failure is HttpRequestException or IOException)
        {
            return false;
        }
    }
}

/// <summary>The page a watch shows: its data contract and the data address its pushed answers are kept under.</summary>
internal sealed record LiveTarget(string Contract, string Address);
