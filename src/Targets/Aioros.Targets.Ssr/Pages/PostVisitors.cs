using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// Who sent a post that loads its models in a scope of its own (live prompts), so a page the engine keeps live after it
/// takes the next step only from the same visitor: the signed-in user's identifier, otherwise a random browser id in an
/// <c>HttpOnly</c>, <c>SameSite=Strict</c> cookie the answer sets once, as Blazor Server keeps a circuit behind the
/// connection that opened it (SSR-494).
/// </summary>
internal static class PostVisitors
{
    public const string Cookie = "aioros-visitor";

    public static string Of(HttpContext http)
    {
        if (Known(http) is { } known)
        {
            return known;
        }

        var issued = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        http.Response.Cookies.Append(Cookie, issued, new CookieOptions { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/", IsEssential = true });
        return "browser:" + issued;
    }

    /// <summary>The post's visitor when it names one, a signed-in user or a browser's cookie, without giving the browser one.</summary>
    public static string? Known(HttpContext http)
    {
        if (http.User.Identity is { IsAuthenticated: true } identity && (http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? identity.Name) is { Length: > 0 } user)
        {
            return "user:" + identity.AuthenticationType + ":" + user;
        }

        return http.Request.Cookies.TryGetValue(Cookie, out var browser) && browser is { Length: 32 } && browser.All(char.IsAsciiHexDigitLower) ? "browser:" + browser : null;
    }
}
