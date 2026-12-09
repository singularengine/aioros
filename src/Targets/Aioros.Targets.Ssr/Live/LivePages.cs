using System.Collections.Immutable;
using Aioros.Pages;
using Aioros.Routing.Tables;
using Aioros.Routing.Templates;

namespace Aioros.Targets.Ssr.Live;

/// <summary>The pages a live stream may name, matched by path as the router matches them.</summary>
internal sealed class LivePages(RouteTable routes, ImmutableDictionary<string, PageDefinition> pages)
{
    public static LivePages Of(IEnumerable<PageDefinition> pages)
    {
        var routed = pages.DistinctBy(static page => page.Route, StringComparer.Ordinal).ToImmutableDictionary(static page => page.Route, StringComparer.Ordinal);
        return new LivePages(routed.Keys.Aggregate(RouteTable.Empty, static (table, route) => table.Add(route)), routed);
    }

    /// <summary>The page <paramref name="path"/> shows and its route values; none when no page matches.</summary>
    public (PageDefinition Page, RouteValues Values)? Match(string path) =>
        pages.IsEmpty || routes.Match(path) is not { IsMatch: true } match ? null : (pages[match.Template], match.Values);
}
