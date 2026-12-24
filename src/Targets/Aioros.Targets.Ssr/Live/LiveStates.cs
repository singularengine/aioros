using System.Collections.Immutable;
using System.Security.Cryptography;
using Aioros.Pages;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Live;

/// <summary>
/// The live connections whose models their page's posts act on, by the name each stream opens with, as a LiveView's
/// events reach its socket's own process: a post naming an open connection of its page and its user is handed to that
/// connection, whose stream runs it on its models between its pushes, so its changes reach that connection alone. Each
/// connection adds and removes itself; posts read an immutable snapshot.
/// </summary>
public sealed class LiveStates
{
    /// <summary>The header on the script's posts naming the page's live connection.</summary>
    public const string Header = "X-Aioros-Live";

    /// <summary>
    /// The header on an answer whose post ran on the connection it named, so the script keeps its stream: the number of
    /// events the stream had pushed when the post ran, so the script leaves an answer older than the pushes it has shown.
    /// </summary>
    public const string KeptHeader = "X-Aioros-Live-Kept";

    private const string WholeItem = "aioros-answered-whole";

    /// <summary>Notes that the request's answer holds the whole page as its models now render it, so a live connection that ran it has nothing to push for it.</summary>
    internal static void AnsweredWhole(HttpContext http) => http.Items[WholeItem] = true;

    /// <summary>Whether the request's answer held the whole page (<see cref="AnsweredWhole"/>).</summary>
    internal static bool Whole(HttpContext http) => http.Items.ContainsKey(WholeItem);

    private ImmutableDictionary<string, Held> _open = ImmutableDictionary.Create<string, Held>(StringComparer.Ordinal);

    /// <summary>How many connections are open.</summary>
    public int Count => Volatile.Read(ref _open).Count;

    /// <summary>
    /// Names a connection of <paramref name="page"/> for the stream's visitor, the signed-in user or the browser's
    /// <c>aioros-visitor</c> cookie, given to it when it has none (<see cref="Pages.PostVisitors"/>), open until <see cref="Close"/>.
    /// </summary>
    internal string Open(HttpContext http, PageDefinition page, LiveConnection connection)
    {
        var name = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        ImmutableInterlocked.TryAdd(ref _open, name, new Held(page, Pages.PostVisitors.Of(http), connection));
        return name;
    }

    /// <summary>Lets the connection go once its stream ended.</summary>
    public void Close(string name) => ImmutableInterlocked.TryRemove(ref _open, name, out _);

    /// <summary>The open connection a post names, when it is of the same page and the same visitor; nothing for any other request (SSR-500).</summary>
    internal LiveConnection? Of(HttpContext http, PageDefinition page) =>
        HttpMethods.IsPost(http.Request.Method) && http.Request.Headers[Header].ToString() is { Length: > 0 } name
        && Volatile.Read(ref _open).TryGetValue(name, out var held) && ReferenceEquals(held.Page, page) && Pages.PostVisitors.Known(http) is { } visitor && held.Visitor == visitor
            ? held.Connection
            : null;

    private sealed record Held(PageDefinition Page, string Visitor, LiveConnection Connection);
}
