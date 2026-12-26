using Aioros.Targets.Ssr.Documents;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// Redirects a page's answer; the navigation script gets a redirect after a post to another site as a header, since a
/// fetch cannot follow it there.
/// </summary>
internal static class PageRedirects
{
    /// <summary>Redirects to <paramref name="location"/>, a path on this site being under the request's <c>PathBase</c> (<c>UsePathBase</c>).</summary>
    public static void Redirect(HttpContext http, int status, string location, bool back = false)
    {
        location = IsLocal(location) ? http.Request.PathBase + location : location;
        if (back && IsLocal(location) && http.Request.Headers[DocumentParts.NavigationHeader] == "1")
        {
            http.Response.StatusCode = StatusCodes.Status200OK;
            http.Response.Headers[BackHeader] = location;
            return;
        }

        if (status == StatusCodes.Status303SeeOther && http.Request.Headers[DocumentParts.NavigationHeader] == "1" && Elsewhere(http.Request, location))
        {
            http.Response.StatusCode = StatusCodes.Status200OK;
            http.Response.Headers[PageHandler.RedirectHeader] = location;
            return;
        }

        http.Response.StatusCode = status;
        http.Response.Headers.Location = location;
    }

    /// <summary>
    /// The header of a post's answer that goes back to the page the visitor came from, for the framework's script: it goes
    /// back in the browser's history when the entry was opened from that page, as the browser's back button does, and
    /// navigates to it otherwise; a browser without the script follows the <c>303</c> to it.
    /// </summary>
    public const string BackHeader = "X-Aioros-Back";

    /// <summary>The header the framework's script sends with a post and a history step: the page its history entry was opened from.</summary>
    public const string FromHeader = "X-Aioros-From";

    /// <summary>
    /// The app's page the visitor came from: the page the script names (<see cref="FromHeader"/>), else the same-site
    /// <c>Referer</c> of a navigation; a path on this site other than the request's own, without its base, or nothing.
    /// </summary>
    public static string? Referrer(HttpRequest request)
    {
        var named = request.Headers[FromHeader].ToString();
        var from = named.Length > 0 ? Local(request, named) : Uri.TryCreate(request.Headers.Referer.ToString(), UriKind.Absolute, out var referer)
            && string.Equals(referer.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase) && string.Equals(referer.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase)
                ? Local(request, referer.PathAndQuery)
                : null;
        return from is not null && from != (request.Path.Value ?? "/") + request.QueryString ? from : null;
    }

    private static string? Local(HttpRequest request, string path)
    {
        if (Uri.TryCreate(path, UriKind.Absolute, out var absolute) && absolute.Scheme is "http" or "https")
        {
            path = string.Equals(absolute.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase) ? absolute.PathAndQuery : string.Empty;
        }

        var bare = request.PathBase.HasValue && path.StartsWith(request.PathBase.Value, StringComparison.Ordinal) ? path[request.PathBase.Value.Length..] : path;
        return IsLocal(bare) ? bare : null;
    }

    /// <summary>
    /// Whether a location is a path on this site: it starts with one slash, and holds no backslash or control character,
    /// so a browser cannot read it as protocol-relative (<c>//host</c>, <c>/\host</c>), as ASP.NET Core's <c>IsLocalUrl</c>.
    /// </summary>
    public static bool IsLocal(string path) =>
        path.StartsWith('/') && !path.StartsWith("//", StringComparison.Ordinal) && !path.Contains('\\', StringComparison.Ordinal) && !path.Any(char.IsControl);

    private static bool Elsewhere(HttpRequest request, string location) =>
        Uri.TryCreate(location, UriKind.Absolute, out var target)
        && (target.Scheme == Uri.UriSchemeHttp || target.Scheme == Uri.UriSchemeHttps)
        && !(string.Equals(target.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(target.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase));
}
