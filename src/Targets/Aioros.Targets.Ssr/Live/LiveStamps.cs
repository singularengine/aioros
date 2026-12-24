using System.Globalization;
using Aioros.Runtime.Caching;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Live;

/// <summary>
/// The clock of the app's data versions a live page was loaded at, written into the page (<see cref="Meta"/>) and sent
/// back by the stream it opens (<see cref="Query"/>): an invalidation between the page's render and its stream's opening
/// reached no stream, so a stream whose page read a key invalidated since pushes the page at once, as Phoenix LiveView
/// renders again when its socket connects, only when something it read changed.
/// </summary>
internal static class LiveStamps
{
    /// <summary>The meta element naming the clock.</summary>
    public const string Meta = "aioros-live-at";

    /// <summary>The stream's query parameter carrying it back.</summary>
    public const string Query = "_at";

    private static readonly object Key = new();

    /// <summary>Notes the clock before the page's loaders run.</summary>
    public static void Note(HttpContext http)
    {
        if (http.RequestServices.GetService(typeof(DataVersions)) is DataVersions versions)
        {
            http.Items[Key] = versions.Clock;
        }
    }

    /// <summary>The clock noted for this answer, if any.</summary>
    public static long? Of(HttpContext http) => http.Items.TryGetValue(Key, out var value) && value is long clock ? clock : null;

    /// <summary>The clock a stream's page was loaded at, from its query.</summary>
    public static long? Sent(HttpContext http) =>
        long.TryParse(http.Request.Query[Query].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var clock) ? clock : null;
}
