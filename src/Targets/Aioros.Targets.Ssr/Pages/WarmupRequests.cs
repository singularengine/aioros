using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Aioros.Pages;
using Aioros.Routing.Tables;
using Aioros.Runtime.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Themes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// The requests warmup makes without a client: a sample URL for each parameterized route, from the app's precompile and
/// sitemap sources, and the post whose button names no field, which warms the post path and changes nothing.
/// </summary>
internal static partial class WarmupRequests
{
    private static readonly byte[] NoField = Encoding.ASCII.GetBytes(PlanForms.ButtonField + "=" + int.MaxValue.ToString(CultureInfo.InvariantCulture) + "%7C");

    public static async Task<Dictionary<string, PageRequest>> SamplesAsync(List<PageDefinition> pages, IServiceProvider services, CancellationToken cancellationToken)
    {
        var samples = new Dictionary<string, PageRequest>(StringComparer.Ordinal);
        var table = pages.Where(page => !page.Route.StartsWith("/_", StringComparison.Ordinal)).Aggregate(RouteTable.Empty, (routes, page) => routes.Add(page.Route));
        var sources = services.GetServices<IPrecompileSource>().Select(source => (Func<CancellationToken, IAsyncEnumerable<string>>)source.UrlsAsync)
            .Concat(services.GetServices<ISitemapSource>().Select(source => (Func<CancellationToken, IAsyncEnumerable<string>>)source.UrlsAsync));
        foreach (var urls in sources)
        {
            await foreach (var url in urls(cancellationToken))
            {
                var path = Uri.TryCreate(url, UriKind.Absolute, out var absolute) ? absolute.AbsolutePath : url;
                var match = table.Match(path);
                if (match.IsMatch && match.Template.Contains('{', StringComparison.Ordinal))
                {
                    samples.TryAdd(match.Template, new PageRequest(path, match.Values.All, ImmutableDictionary<string, string>.Empty));
                }
            }
        }

        return samples;
    }

    /// <summary>
    /// A sample URL for a route with parameters from the links the app's own warmed pages write (a catalogue's links to
    /// <c>/book/3</c> for <c>/book/{id}</c>), the first in the order they are written, as a crawler finds a site's pages
    /// from its links; nothing when no page links to the route.
    /// </summary>
    public static PageRequest? Linked(List<PageDefinition> pages, PageDefinition page, List<WarmupOutcome> outcomes, PageHandler handler)
    {
        var table = pages.Where(static other => !other.Route.StartsWith("/_", StringComparison.Ordinal)).Aggregate(RouteTable.Empty, static (routes, other) => routes.Add(other.Route));
        foreach (var warmed in outcomes.Where(static outcome => !outcome.Route.Contains('{', StringComparison.Ordinal) && !outcome.Route.StartsWith("/_", StringComparison.Ordinal)))
        {
            foreach (var path in Links(warmed, handler))
            {
                var match = table.Match(path);
                if (match.IsMatch && match.Template == page.Route)
                {
                    return new PageRequest(path, match.Values.All, ImmutableDictionary<string, string>.Empty);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// The local paths a warmed page's body links to, from its <c>href</c> attributes, without their query or fragment: the
    /// body its plan writes for the warm-up's models, or its engine's render when it keeps no plan.
    /// </summary>
    private static List<string> Links(WarmupOutcome warmed, PageHandler handler)
    {
        if (!handler.Plans.TryGet(warmed.Route, ThemeSwitch.Light, out var cached))
        {
            return [];
        }

        var body = new System.Buffers.ArrayBufferWriter<byte>();
        try
        {
            using (StateSeals.Use(null))
            {
                cached.Page.Plan.RenderBody(body, warmed.Models.IsDefault ? [] : warmed.Models, warmed.Route);
            }
        }
        catch (Exception error) when (error is not OutOfMemoryException and not OperationCanceledException)
        {
            return [];
        }

        return [.. Hrefs().Matches(Encoding.UTF8.GetString(body.WrittenSpan)).Select(static match => System.Net.WebUtility.HtmlDecode(match.Groups[1].Value))
            .Select(static href => href[..(href.IndexOfAny(['?', '#']) is var end and >= 0 ? end : href.Length)]).Where(static path => path.Length > 1)];
    }

    [System.Text.RegularExpressions.GeneratedRegex("href=\"(/[^\"/][^\"]*)\"")]
    private static partial System.Text.RegularExpressions.Regex Hrefs();

    public static async Task<int> PostAsync(PageDefinition page, PageRequest request, IServiceProvider services, PageHandler handler, CancellationToken cancellationToken)
    {
        var http = new DefaultHttpContext { RequestServices = services, RequestAborted = cancellationToken };
        http.Request.Method = HttpMethods.Post;
        http.Request.Path = request.Path;
        foreach (var (key, value) in request.RouteValues)
        {
            http.Request.RouteValues[key] = value;
        }

        http.Request.ContentType = "application/x-www-form-urlencoded";
        http.Request.Headers[DocumentParts.NavigationHeader] = "1";
        http.Request.Body = new MemoryStream(NoField, writable: false);
        http.Response.Body = Stream.Null;
        await handler.PostAsync(http, page);
        return http.Response.StatusCode;
    }
}
