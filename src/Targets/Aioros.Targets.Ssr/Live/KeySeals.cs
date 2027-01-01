using System.Security.Claims;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Live;

/// <summary>
/// The seals of the keys a live page's loaders read, for the user of the request (<see cref="DataVersions.Seal"/>): a data
/// answer gives one with each key, and the installed app's live stream watches only the keys it names with theirs, so a
/// client watches only what the server's loaders read for it. The user is the signed-in one's name identifier, or name,
/// and one value for every visitor who is not signed in, who may read the same data.
/// </summary>
internal sealed record KeySeals(DataVersions Versions, string User)
{
    /// <summary>The seals of a page's answers to <paramref name="http"/>; none for a page that is not live or an app without data versions.</summary>
    public static KeySeals? For(HttpContext http, PageDefinition page) =>
        page.Live ? For(http) : null;

    /// <summary>The seals of the request's user; none for an app without data versions.</summary>
    public static KeySeals? For(HttpContext http) =>
        http.RequestServices.GetService<DataVersions>() is { } versions ? new KeySeals(versions, UserOf(http.User)) : null;

    public string Of(string key) => Versions.Seal(User, key);

    public bool Opens(string key, string? seal) => Versions.Opens(User, key, seal);

    private static string UserOf(ClaimsPrincipal user) =>
        user.Identity is { IsAuthenticated: true } identity ? "user:" + (user.FindFirstValue(ClaimTypes.NameIdentifier) ?? identity.Name ?? string.Empty) : "visitor";
}
