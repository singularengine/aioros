using System.Buffers;
using System.Collections.Immutable;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Functions;
using Aioros.Runtime.Pages;
using Aioros.Targets.Ssr.Access;
using Aioros.Targets.Ssr.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;

namespace Aioros.Targets.Ssr.Live;

/// <summary>
/// The views an installed app's stream shows, named in its query as <c>page={path and query}</c> and
/// <c>view={instance key}:{keys it read}</c>, with the page's data contract in <c>X-Aioros-Contract</c>. When an
/// invalidation reaches one, its loader runs again, alone and behind its error boundary, as <c>/_data</c> with
/// <c>X-Aioros-View</c> runs it, under the page's access rules and with the stream's user, and its answer goes as a
/// <see cref="RemoteLiveKeys.DataEvent"/> when it fits the limit (Phoenix LiveView renders per connection on a PubSub
/// message; the app then takes it as TanStack Query takes <c>setQueryData</c> from a socket). Anything else is sent as keys
/// only, so the app refetches it over <c>/_data</c>. Each view's last answer is kept with its tag: when the next differs
/// from it only by appended text, the stream sends the appended parts (<see cref="RemoteLiveKeys.DeltaEvent"/>, with the
/// server's epoch, the data clock noted before the view's loader ran, and the tags of both answers) instead, which fits the limit where the whole answer may not, as Phoenix
/// LiveView sends only what changed since the render it sent that connection. A new stream keeps nothing, so its first
/// answer of each view is whole, and the bases every stream keeps are bounded together (<see cref="HeldAnswers"/>). The stream that owns it is its only reader and writer.
/// </summary>
internal sealed class LiveData : IDisposable
{
    private static readonly JsonWriterOptions Options = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly HttpContext _http;

    private readonly PageDefinition _page;

    private readonly PageRequest _request;

    private readonly int _limit;

    private readonly DataVersions _versions;

    private readonly HeldAnswers _held;

    private readonly Dictionary<int, (JsonElement Answer, string Tag, int Bytes)> _read = [];

    private ImmutableArray<(int View, ImmutableArray<string> Keys)> _views;

    private LiveData(HttpContext http, PageDefinition page, PageRequest request, ImmutableArray<(int View, ImmutableArray<string> Keys)> views, int limit, (DataVersions Versions, HeldAnswers Held) shared) =>
        (_http, _page, _request, _views, _limit, _versions, _held) = (http, page, request, views, limit, shared.Versions, shared.Held);

    /// <summary>The raw values of <paramref name="name"/> in a query, still escaped.</summary>
    public static IEnumerable<string> Parameters(string? query, string name) =>
        (query ?? string.Empty).TrimStart('?').Split('&')
            .Where(part => part.Length > name.Length && part[name.Length] == '=' && part.StartsWith(name, StringComparison.Ordinal))
            .Select(part => part[(name.Length + 1)..]);

    /// <summary>
    /// The views a stream names, each with the keys it names that the stream watches; none when the limit is zero, or the
    /// page, its contract or every view is unknown or names no watched key.
    /// </summary>
    public static LiveData? For(HttpContext http, LivePages pages, string? query, int limit, (DataVersions Versions, HeldAnswers Held, ImmutableHashSet<string> Watched) shared)
    {
        if (limit == 0 || Parameters(query, "page").FirstOrDefault() is not { Length: > 0 } named)
        {
            return null;
        }

        var target = Uri.UnescapeDataString(named);
        var split = target.IndexOf('?', StringComparison.Ordinal);
        var path = split < 0 ? target : target[..split];
        if (pages.Match(path) is not { } matched || http.Request.Headers[ServerFunctionGroup.ContractHeader] != matched.Page.DataContract)
        {
            return null;
        }

        var (page, values) = matched;

        var views = Parameters(query, "view").Select(view => Named(page, view)).Where(static view => view.View >= 0)
            .GroupBy(static view => view.View, (view, named) => (View: view, Keys: named.SelectMany(static each => each.Keys).Where(shared.Watched.Contains).Distinct(StringComparer.Ordinal).ToImmutableArray()))
            .Where(static view => !view.Keys.IsEmpty)
            .ToImmutableArray();
        return views.IsEmpty ? null : new LiveData(http, page, Request(http, path, values.All, split < 0 ? string.Empty : target[split..]), views, limit, (shared.Versions, shared.Held));
    }

    /// <summary>The data or delta events of the views <paramref name="invalidation"/> reaches, each read again.</summary>
    public async IAsyncEnumerable<SseItem<string>> AnswersAsync(Invalidation invalidation, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var reached = _views.Where(view => invalidation.Meets(view.Keys)).ToImmutableArray();
        if (reached.IsEmpty || (!_page.Access.IsEmpty && await AccessRules.RefusedAsync(_http, _page.Access).ConfigureAwait(false) is not null))
        {
            yield break;
        }

        foreach (var (view, _) in reached)
        {
            var clock = _versions.Clock;
            var result = await PageLoader.LoadViewResultAsync(_http.RequestServices, _page, _request, view, cancellationToken).ConfigureAwait(false);
            if (!result.Keys.IsDefaultOrEmpty)
            {
                _views = _views.Select(known => known.View == view ? (view, result.Keys) : known).ToImmutableArray();
            }

            if (Event(view, result, clock) is { } sent)
            {
                yield return sent;
            }
        }
    }

    /// <summary>
    /// The event of a view's new answer: the text appended since the answer read before when only text was appended and the
    /// delta fits the limit, otherwise the whole answer when it fits; none beyond, so the keys alone go.
    /// </summary>
    private SseItem<string>? Event(int view, ViewResult result, long clock)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, Options))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("views");
            PageDataJson.View(writer, _page.Views[view], result.Outcome, result.Keys, KeySeals.For(_http, _page));
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        var (answer, tag) = Read(buffer, _page.Views[view].Key);
        var before = _read.Remove(view, out var read) ? read : default;
        if (_held.Swap(before.Bytes, buffer.WrittenCount <= LiveDeltas.MaxHeldBytes ? buffer.WrittenCount : 0))
        {
            _read[view] = (answer, tag, buffer.WrittenCount);
        }

        if (before.Tag is not null && LiveDeltas.Diff(before.Answer, answer) is { } edits && Delta(view, clock, before.Tag, tag, edits) is { } delta)
        {
            return new SseItem<string>(delta, RemoteLiveKeys.DeltaEvent);
        }

        return buffer.WrittenCount <= _limit ? new SseItem<string>(Encoding.UTF8.GetString(buffer.WrittenSpan), RemoteLiveKeys.DataEvent) : null;
    }

    /// <summary>Gives back to the budget the bases the stream kept, as it ends.</summary>
    public void Dispose()
    {
        _held.Swap(_read.Values.Sum(static read => (long)read.Bytes), 0);
        _read.Clear();
    }

    private static (JsonElement Answer, string Tag) Read(ArrayBufferWriter<byte> buffer, string key)
    {
        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        var answer = document.RootElement.GetProperty("views").GetProperty(key).Clone();
        return (answer, LiveDeltas.Tag(answer));
    }

    private string? Delta(int view, long clock, string from, string to, ImmutableArray<TextEdit> edits)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, Options))
        {
            writer.WriteStartObject();
            writer.WriteString("epoch", _versions.Epoch);
            writer.WriteNumber("clock", clock);
            writer.WriteString("view", _page.Views[view].Key);
            writer.WriteString("base", from);
            writer.WriteString("at", to);
            LiveDeltas.Write(writer, edits);
            writer.WriteEndObject();
        }

        return buffer.WrittenCount <= _limit ? Encoding.UTF8.GetString(buffer.WrittenSpan) : null;
    }

    private static (int View, ImmutableArray<string> Keys) Named(PageDefinition page, string named)
    {
        var colon = named.IndexOf(':', StringComparison.Ordinal);
        var key = Uri.UnescapeDataString(colon < 0 ? named : named[..colon]);
        ImmutableArray<string> keys = colon < 0 ? [] : [.. RemoteLiveKeys.Parse(named[(colon + 1)..])];
        var view = Enumerable.Range(0, page.Views.Length).FirstOrDefault(index => page.Views[index].Key == key && page.Views[index].View.Loader is { Write: not null } && page.Views[index].List is null, -1);
        return (view, keys);
    }

    private static PageRequest Request(HttpContext http, string path, ImmutableDictionary<string, string> values, string query) =>
        new(path, values, QueryHelpers.ParseQuery(query).ToImmutableDictionary(static pair => pair.Key, static pair => pair.Value.ToString(), StringComparer.OrdinalIgnoreCase))
        {
            User = http.User,
            Cookies = http.Request.Cookies.ToImmutableDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal),
        };
}
