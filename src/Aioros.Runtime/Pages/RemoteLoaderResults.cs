using System.Collections.Immutable;
using System.Net;
using System.Text;
using System.Text.Json;
using Aioros.Functions;
using Aioros.Pages;
using Aioros.Runtime.Functions;
using Aioros.Runtime.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Runtime.Pages;

/// <summary>
/// The installed app's loader results: one <c>GET /_data{route}?{query}</c> to the server per navigation or revalidation,
/// as Remix's single fetch and SvelteKit's <c>__data.json</c>, read back with the code the generator emitted for each
/// loader's data. A view's answer the live stream pushed (<see cref="RemoteLiveKeys.DataEvent"/>) is taken once in place of
/// its request, as TanStack Query reads what <c>setQueryData</c> put in its cache. While a live stream watches a page, the
/// last answer of each of its views, read from <c>/_data</c> or from the stream, is held as the base of the stream's text
/// deltas (<see cref="LiveDeltas"/>), and dropped when the watch ends or the stream opens again. The seal each answer gives
/// a key its loader read is kept for the live stream, which watches only keys named with their seals.
/// </summary>
public sealed class RemoteLoaderResults(HttpClient http) : ILoaderResults
{
    public const string Prefix = "/_data";

    /// <summary>The name of the client the app's <see cref="IHttpClientFactory"/> creates for the server's data and live stream.</summary>
    public const string ClientName = "Aioros.Data";

    private ImmutableDictionary<(string Address, string View), JsonElement> _pushed = ImmutableDictionary<(string Address, string View), JsonElement>.Empty;

    private ImmutableDictionary<(string Address, string View), HeldAnswer> _held = ImmutableDictionary<(string Address, string View), HeldAnswer>.Empty;

    private ImmutableDictionary<string, int> _watched = ImmutableDictionary.Create<string, int>(StringComparer.Ordinal);

    private ImmutableDictionary<string, string> _read = ImmutableDictionary.Create<string, string>(StringComparer.Ordinal);

    private ImmutableDictionary<string, string> _seals = ImmutableDictionary.Create<string, string>(StringComparer.Ordinal);

    private TaskCompletionSource _resealed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The most key seals the app keeps; past it, those of earlier answers are dropped, and read again with the data.</summary>
    public const int MostSeals = 4096;

    /// <summary>Asks <c>/_data</c> for one view instance's results alone, by its key.</summary>
    public const string ViewHeader = "X-Aioros-View";

    /// <summary>
    /// The data clock a live page's <c>/_data</c> answer was read at, <c>{epoch}.{clock}.{seal}</c> (<c>DataVersions.Stamp</c>),
    /// which tells the live stream's deltas older than that answer from those it has not seen.
    /// </summary>
    public const string StampHeader = "X-Aioros-Live-At";

    public HttpClient Http { get; } = http;

    public async ValueTask<LoaderResults> LoadAsync(PageDefinition page, PageRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(request);
        using var message = new HttpRequestMessage(HttpMethod.Get, new Uri(Address(request), UriKind.Relative));
        message.Headers.Add(ServerFunctionGroup.ContractHeader, page.DataContract);
        using var response = await Http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var outcomes = new LoaderOutcome[page.ModelCount];
        ImmutableArray<ImmutableArray<string>> keys = default;
        switch (response.StatusCode)
        {
            case HttpStatusCode.OK:
                Note(Address(request), response);
                keys = await ReadAsync(response, page, outcomes, Address(request), Stamp(response), cancellationToken);
                break;
            case HttpStatusCode.NotFound:
                outcomes[^1] = await NotFoundAsync(response, cancellationToken);
                break;
            case HttpStatusCode.UpgradeRequired:
                var server = response.Headers.TryGetValues(ServerFunctionGroup.ContractHeader, out var values) ? values.FirstOrDefault() ?? string.Empty : string.Empty;
                throw new ClientOutdatedException("The server sends this page's data in a newer shape; update the app.", server);
            case HttpStatusCode.Unauthorized:
                throw new SignIn.SignInRequiredException("The server asks for a sign-in before it sends the page's data.");
            case HttpStatusCode.Forbidden:
                throw new UnauthorizedAccessException("The server refused the page's data (403).");
            default:
                throw new HttpRequestException($"The page's data could not be loaded ({(int)response.StatusCode}).", null, response.StatusCode);
        }

        return new LoaderResults([.. outcomes], keys);
    }

    public ValueTask<ViewResult> LoadViewAsync(PageDefinition page, PageRequest request, int view, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(request);
        return Pushed(page, request, view) is { } pushed ? ValueTask.FromResult(pushed) : ViewAsync(page, request, view, page.Views[view].Key, cancellationToken);
    }

    /// <summary>One item of a repeated view instance, asked as <c>{key}[{item}]</c>; its result holds that item alone.</summary>
    public ValueTask<ViewResult> LoadItemAsync(PageDefinition page, PageRequest request, int view, string item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        return ViewAsync(page, request, view, ViewItems.RegionKey(page.Views[view].Key, item), cancellationToken);
    }

    /// <summary>Keeps a view's answer the live stream pushed for the page at <paramref name="address"/>, until it is taken or forgotten.</summary>
    internal void Push(string address, string view, JsonElement answer)
    {
        Offer(address, view, answer);
        Hold(address, view, new HeldAnswer(answer, null, null));
    }

    /// <summary>
    /// Applies a text delta of the live stream, read at <paramref name="delta"/>'s clock, to the view's answer held for the
    /// page at <paramref name="address"/>, and pushes the answer it makes, when the held answer's tag is its base and the
    /// answer made has the tag it names. The held answer is pushed as it is when it already has that tag, or when it was
    /// read at the same epoch and a clock at least as late, so it is at least as new (a <c>/_data</c> answer fetched while
    /// older deltas were on their way). Otherwise the held answer is dropped and nothing pushed, so the invalidation that
    /// follows asks <c>/_data</c>.
    /// </summary>
    internal bool Apply(string address, string view, DeltaBase delta, JsonElement edits)
    {
        if (!_held.TryGetValue((address, view), out var held))
        {
            return false;
        }

        var tag = held.Tag ?? LiveDeltas.Tag(held.Answer);
        if (tag == delta.To || (tag != delta.From && held.Stamp is { } stamp && stamp.Epoch == delta.Epoch && delta.Clock is { } clock && stamp.Clock >= clock))
        {
            Offer(address, view, held.Answer);
            return true;
        }

        if (tag != delta.From || LiveDeltas.Apply(held.Answer, edits) is not { } made || LiveDeltas.Tag(made) != delta.To)
        {
            Drop(address, view);
            return false;
        }

        Offer(address, view, made);
        Hold(address, view, new HeldAnswer(made, delta.To, delta.Clock is { } at ? new LiveStamp(delta.Epoch, at) : null));
        return true;
    }

    private void Offer(string address, string view, JsonElement answer) =>
        ImmutableInterlocked.AddOrUpdate(ref _pushed, (address, view), answer, (_, _) => answer);

    /// <summary>Holds the views' answers of the page at <paramref name="address"/> as delta bases while a live stream watches it.</summary>
    internal void Watch(string address) =>
        ImmutableInterlocked.AddOrUpdate(ref _watched, address, 1, static (_, count) => count + 1);

    /// <summary>Ends a watch of <paramref name="address"/>; once none is left, its held answers are dropped.</summary>
    internal void Unwatch(string address)
    {
        ImmutableInterlocked.Update(ref _watched, static (watched, address) =>
            watched.TryGetValue(address, out var count) && count > 1 ? watched.SetItem(address, count - 1) : watched.Remove(address), address);
        if (!_watched.ContainsKey(address))
        {
            Drop(address);
        }
    }

    /// <summary>Drops every answer held for the page at <paramref name="address"/>, as after a gap in its stream.</summary>
    internal void Drop(string address) =>
        ImmutableInterlocked.Update(ref _held, static (held, address) => held.RemoveRange(held.Keys.Where(key => key.Address == address)), address);

    /// <summary>Drops the answer held for one view of the page at <paramref name="address"/>.</summary>
    internal void Drop(string address, string view) => ImmutableInterlocked.TryRemove(ref _held, (address, view), out _);

    private void Hold(string address, string view, HeldAnswer held)
    {
        if (!_watched.ContainsKey(address))
        {
            return;
        }

        if (System.Runtime.InteropServices.JsonMarshal.GetRawUtf8Value(held.Answer).Length > LiveDeltas.MaxHeldBytes)
        {
            Drop(address, view);
            return;
        }

        ImmutableInterlocked.AddOrUpdate(ref _held, (address, view), held, (_, _) => held);
    }

    /// <summary>
    /// The data clock the last <c>/_data</c> answer for the page at <paramref name="address"/> named, taken once: what its
    /// live stream sends when it opens, so the server sends at once the keys invalidated since (<c>_at</c>).
    /// </summary>
    internal string? TakeRead(string address) => ImmutableInterlocked.TryRemove(ref _read, address, out var read) ? read : null;

    /// <summary>The seal the last answer that read <paramref name="key"/> gave it, which the live stream names with the key; none when no answer gave one.</summary>
    internal string? SealOf(string key) => _seals.GetValueOrDefault(key);

    /// <summary>Completes when the next answer gives key seals: the live stream the server refused for its seals then opens again with the new ones.</summary>
    internal Task Resealed => Volatile.Read(ref _resealed).Task;

    private void Note(string address, HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues(StampHeader, out var values) && values.FirstOrDefault() is { Length: > 0 } stamp)
        {
            ImmutableInterlocked.AddOrUpdate(ref _read, address, stamp, (_, _) => stamp);
        }
    }

    /// <summary>The data clock a <c>/_data</c> answer names (<see cref="StampHeader"/>); none when it names none or cannot be read.</summary>
    private static LiveStamp? Stamp(HttpResponseMessage response) =>
        response.Headers.TryGetValues(StampHeader, out var values) && values.FirstOrDefault() is { } stamp && stamp.IndexOf('.', StringComparison.Ordinal) is var dot and > 0
        && stamp.AsSpan(dot + 1) is var rest && (rest.IndexOf('.') is var end and >= 0 ? rest[..end] : rest) is var digits
        && long.TryParse(digits, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var clock)
            ? new LiveStamp(stamp[..dot], clock)
            : null;

    /// <summary>The answer the live stream pushed for the view, taken once; none when it pushed none.</summary>
    private ViewResult? Pushed(PageDefinition page, PageRequest request, int view)
    {
        var instance = page.Views[view];
        if (!ImmutableInterlocked.TryRemove(ref _pushed, (Address(request), instance.Key), out var answer))
        {
            return null;
        }

        return instance.View.Loader is { } loader ? new ViewResult(View(answer, loader), Keys(answer)) : new ViewResult(new LoaderOutcome(ViewState.Hidden), []);
    }

    /// <summary>Forgets the answers pushed for the page at <paramref name="address"/> that were not taken.</summary>
    internal void Forget(string address) =>
        ImmutableInterlocked.Update(ref _pushed, static (pushed, address) => pushed.RemoveRange(pushed.Keys.Where(key => key.Address == address)), address);

    private async ValueTask<ViewResult> ViewAsync(PageDefinition page, PageRequest request, int view, string named, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var instance = page.Views[view];

        using var message = new HttpRequestMessage(HttpMethod.Get, new Uri(Address(request), UriKind.Relative));
        message.Headers.Add(ServerFunctionGroup.ContractHeader, page.DataContract);
        message.Headers.Add(ViewHeader, named);
        using var response = await Http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        switch (response.StatusCode)
        {
            case HttpStatusCode.OK:
                Note(Address(request), response);
                await using (var stream = await response.Content.ReadAsStreamAsync(cancellationToken))
                {
                    using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                    if (document.RootElement.TryGetProperty("views", out var views) && views.TryGetProperty(instance.Key, out var answer) && instance.View.Loader is { } loader)
                    {
                        if (named == instance.Key)
                        {
                            Hold(Address(request), instance.Key, new HeldAnswer(answer.Clone(), null, Stamp(response)));
                        }

                        return new ViewResult(View(answer, loader), Keys(answer));
                    }

                    return new ViewResult(new LoaderOutcome(ViewState.Hidden), []);
                }

            case HttpStatusCode.UpgradeRequired:
                var server = response.Headers.TryGetValues(ServerFunctionGroup.ContractHeader, out var values) ? values.FirstOrDefault() ?? string.Empty : string.Empty;
                throw new ClientOutdatedException("The server sends this page's data in a newer shape; update the app.", server);
            case HttpStatusCode.Unauthorized:
                throw new SignIn.SignInRequiredException("The server asks for a sign-in before it sends the view's data.");
            case HttpStatusCode.Forbidden:
                throw new UnauthorizedAccessException("The server refused the view's data (403).");
            default:
                throw new HttpRequestException($"The view's data could not be loaded ({(int)response.StatusCode}).", null, response.StatusCode);
        }
    }

    /// <summary>The data request of a page: <c>/_data</c>, the page's path and its query.</summary>
    public static string Address(PageRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var address = new StringBuilder(Prefix).Append(request.Path.StartsWith('/') ? request.Path : "/" + request.Path);
        var separator = '?';
        foreach (var (name, value) in request.Query.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            address.Append(separator).Append(Uri.EscapeDataString(name)).Append('=').Append(Uri.EscapeDataString(value));
            separator = '&';
        }

        return address.ToString();
    }

    private async Task<ImmutableArray<ImmutableArray<string>>> ReadAsync(HttpResponseMessage response, PageDefinition page, LoaderOutcome[] outcomes, string address, LiveStamp? stamp, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = document.RootElement;
        if (root.GetProperty("type").GetString() == "redirect")
        {
            outcomes[^1] = LoaderResult.Redirect(root.GetProperty("location").GetString()!);
            return [];
        }

        var views = root.TryGetProperty("views", out var found) ? found : default;
        if (views.ValueKind == JsonValueKind.Object && _watched.ContainsKey(address))
        {
            foreach (var view in views.EnumerateObject())
            {
                Hold(address, view.Name, new HeldAnswer(view.Value.Clone(), null, stamp));
            }
        }

        Read(page, root.GetProperty("segments"), views).CopyTo(outcomes);
        return ReadKeys(page, root.GetProperty("segments"), views);
    }

    /// <summary>The keys each slot's loader read on the server, by slot; empty when none read any.</summary>
    private ImmutableArray<ImmutableArray<string>> ReadKeys(PageDefinition page, JsonElement segments, JsonElement views)
    {
        var keys = new ImmutableArray<string>[page.ModelCount];
        var any = false;
        var index = 0;
        foreach (var segment in segments.EnumerateArray())
        {
            if (index < keys.Length && segment.ValueKind == JsonValueKind.Object)
            {
                keys[index] = Keys(segment);
                any |= !keys[index].IsEmpty;
            }

            index++;
        }

        for (var view = 0; view < page.Views.Length && views.ValueKind == JsonValueKind.Object; view++)
        {
            if (views.TryGetProperty(page.Views[view].Key, out var answer))
            {
                keys[page.FirstView + view] = Keys(answer);
                any |= !keys[page.FirstView + view].IsEmpty;
            }
        }

        return any ? [.. keys.Select(static own => own.IsDefault ? [] : own)] : [];
    }

    private static async Task<LoaderOutcome> NotFoundAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = document.RootElement;
        return root.TryGetProperty("segments", out var segments) && root.TryGetProperty("contract", out var contract)
            ? new LoaderOutcome(new RemoteNotFound(contract.GetString() ?? string.Empty, segments.Clone())) { NotFound = true }
            : LoaderResult.NotFound();
    }

    internal static ImmutableArray<LoaderOutcome> Read(PageDefinition page, JsonElement segments, JsonElement views = default)
    {
        var outcomes = new LoaderOutcome[page.ModelCount];
        var index = 0;
        foreach (var segment in segments.EnumerateArray())
        {
            if (index < outcomes.Length && segment.ValueKind == JsonValueKind.Object)
            {
                outcomes[index] = Segment(segment, index < page.Layouts.Length ? page.Layouts[index].Loader : page.Loader);
            }

            index++;
        }

        for (var view = 0; view < page.Views.Length && views.ValueKind == JsonValueKind.Object; view++)
        {
            var instance = page.Views[view];
            if (instance.View.Loader is { } loader && views.TryGetProperty(instance.Key, out var answer))
            {
                outcomes[page.FirstView + view] = View(answer, loader);
            }
        }

        return [.. outcomes];
    }

    private static LoaderOutcome View(JsonElement answer, LoaderDefinition loader)
    {
        if (answer.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
        {
            return new LoaderOutcome(new ItemResults([.. items.EnumerateArray().Select(item => new ItemResult(item.GetProperty("key").GetString() ?? string.Empty, null, View(item, loader)))]));
        }

        return answer.TryGetProperty("state", out var state)
            ? new LoaderOutcome(state.GetString() == ViewState.Hidden.Name ? ViewState.Hidden : ViewState.Failed)
            : new LoaderOutcome(loader.Read is { } read && answer.TryGetProperty("data", out var data) ? read(data) : null);
    }

    private static LoaderOutcome Segment(JsonElement segment, LoaderDefinition? loader) =>
        new(loader?.Read is { } read && segment.TryGetProperty("data", out var data) ? read(data) : null)
        {
            Title = segment.TryGetProperty("title", out var title) ? title.GetString() : null,
            Metadata = segment.TryGetProperty("metadata", out var metadata) ? Metadata(metadata) : null,
        };

    /// <summary>The keys an answer's loader read, keeping the seals the answer gives them in the same order.</summary>
    private ImmutableArray<string> Keys(JsonElement answer)
    {
        ImmutableArray<string> keys = answer.TryGetProperty("keys", out var read) && read.ValueKind == JsonValueKind.Array
            ? [.. read.EnumerateArray().Select(static key => key.GetString() ?? string.Empty)]
            : [];
        if (keys.IsEmpty || !answer.TryGetProperty("seals", out var seals) || seals.ValueKind != JsonValueKind.Array || seals.GetArrayLength() != keys.Length)
        {
            return keys;
        }

        var given = keys.Zip(seals.EnumerateArray(), static (key, seal) => KeyValuePair.Create(key, seal.ValueKind == JsonValueKind.String ? seal.GetString() ?? string.Empty : string.Empty)).ToList();
        ImmutableInterlocked.Update(ref _seals, static (kept, given) => (kept.Count + given.Count > MostSeals ? kept.Clear() : kept).SetItems(given), given);
        Interlocked.Exchange(ref _resealed, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).TrySetResult();
        return keys;
    }

    private static PageMetadata Metadata(JsonElement metadata) => new(
        Text(metadata, "description"),
        Text(metadata, "canonical"),
        Text(metadata, "image"),
        Text(metadata, "type") ?? PageMetadata.None.Type,
        !metadata.TryGetProperty("indexable", out var indexable) || indexable.GetBoolean());

    private static string? Text(JsonElement element, string name) => element.TryGetProperty(name, out var value) ? value.GetString() : null;
}

/// <summary>A view's answer held as the base of the live stream's text deltas, with its tag once it is known and the data clock it was read at.</summary>
internal sealed record HeldAnswer(JsonElement Answer, string? Tag, LiveStamp? Stamp);

/// <summary>A data clock of the server's data versions: its epoch and its count.</summary>
internal sealed record LiveStamp(string Epoch, long Clock);

/// <summary>What a delta names of the answers it joins: the epoch and clock it was read at, the tag of its base and of the answer it makes.</summary>
internal sealed record DeltaBase(string Epoch, long? Clock, string From, string To);

/// <summary>
/// The not-found page's loader results that the server sent with a <c>404</c>, loaded for the path that was not found, so
/// the installed app shows the not-found page from the same answer.
/// </summary>
public sealed class RemoteNotFound(string contract, JsonElement segments)
{
    public string Contract { get; } = contract;

    /// <summary>The results of the not-found page's segments, read with its loaders; fails when they come in another shape.</summary>
    public ImmutableArray<LoaderOutcome> Read(PageDefinition notFound)
    {
        ArgumentNullException.ThrowIfNull(notFound);
        return Contract == notFound.DataContract
            ? RemoteLoaderResults.Read(notFound, segments)
            : throw new ClientOutdatedException("The server sends the not-found page's data in a newer shape; update the app.", Contract);
    }
}

public static class RemoteLoaderResultsRegistration
{
    /// <summary>
    /// Registers where the installed app gets its pages' loader results: from the server at <paramref name="server"/>
    /// (<c>Aioros:Server</c>), through the named client <see cref="RemoteLoaderResults.ClientName"/>, so a handler added with
    /// <c>ConfigureHttpClientDefaults</c> covers the data and the live stream as it covers the server functions; or, without
    /// one, nowhere, so the loaders run in process as on the website. The client lives as long as the app, so its
    /// connections are renewed every two minutes instead of its handler, as Microsoft's guidance on long-lived clients advises.
    /// </summary>
    public static IServiceCollection AddRemoteLoaderResults(this IServiceCollection services, Uri? server)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (server is null)
        {
            return services;
        }

        services.AddHttpClient(RemoteLoaderResults.ClientName, http => http.BaseAddress = server)
            .ConfigurePrimaryHttpMessageHandler(static () => new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) })
            .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
        return services.AddSingleton<ILoaderResults>(static provider => new RemoteLoaderResults(provider.GetRequiredService<IHttpClientFactory>().CreateClient(RemoteLoaderResults.ClientName)));
    }
}
