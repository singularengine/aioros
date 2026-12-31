using Aioros.Runtime.Caching;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Live;

/// <summary>
/// The stamp of the app's data versions a live page was loaded at (<see cref="DataVersions.Stamp"/>), written into the
/// page (<see cref="Meta"/>) and sent back by the stream it opens (<see cref="Query"/>): an invalidation between the page's
/// render and its stream's opening reached no stream, so a stream whose page read a key invalidated since pushes the page
/// at once, as Phoenix LiveView renders again when its socket connects, only when something it read changed. A stamp of
/// another process (a restart, another server), or one that cannot be read, pushes the page too, as LiveView remounts a
/// socket whose session it does not know.
/// </summary>
internal static class LiveStamps
{
    /// <summary>The meta element naming the clock.</summary>
    public const string Meta = "aioros-live-at";

    /// <summary>The stream's query parameter carrying it back.</summary>
    public const string Query = "_at";

    private static readonly object Key = new();

    /// <summary>Notes the stamp before the page's loaders run.</summary>
    public static void Note(HttpContext http)
    {
        if (http.RequestServices.GetService(typeof(DataVersions)) is DataVersions versions)
        {
            http.Items[Key] = versions.Stamp;
        }
    }

    /// <summary>The stamp noted for this answer, if any.</summary>
    public static string? Of(HttpContext http) => http.Items.TryGetValue(Key, out var value) ? value as string : null;

    /// <summary>The stamp a stream's page was loaded at, from its query; none when the stream sent none.</summary>
    public static string? Sent(HttpContext http) => http.Request.Query.TryGetValue(Query, out var stamp) ? stamp.ToString() : null;
}
