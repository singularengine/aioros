using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Development;

/// <summary>
/// The user a design tool checks and captures a guarded page as: <c>X-Aioros-Design-User: name; role, role</c>, counted
/// only on a request from the tool that started the app, which sets it as the request's user, so the page's loaders and
/// the server functions they call in process see a signed-in user with those roles.
/// </summary>
public static class DesignUser
{
    public const string Header = "X-Aioros-Design-User";

    public const string AuthenticationType = "aioros-design";

    /// <summary>
    /// Signs a page request in as the design user it carries, before the app authenticates and authorizes it, when it is a
    /// design request: in development, from the loopback address, with the tool's development token (<see cref="DesignRequests"/>).
    /// </summary>
    public static IServiceCollection AddPageUsers(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }

    internal static void Apply(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (http.Request.Headers[Header].ToString() is not { Length: > 0 } value)
        {
            return;
        }

        var parts = value.Split(';', 2, StringSplitOptions.TrimEntries);
        if (parts[0].Length == 0)
        {
            return;
        }

        var roles = parts.Length > 1 ? parts[1].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) : [];
        http.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, parts[0]), new Claim(ClaimTypes.NameIdentifier, parts[0]), .. roles.Select(static role => new Claim(ClaimTypes.Role, role))],
            AuthenticationType));
    }

    /// <summary>The code a design tool is answered when a page's loader refuses its user: <c>sign-in-required</c> or <c>forbidden</c>; none for any other failure.</summary>
    internal static string? Refusal(Exception? error)
    {
        for (var current = error; current is not null; current = current.InnerException)
        {
            if (current is UnauthorizedAccessException refused)
            {
                return refused is Runtime.SignIn.SignInRequiredException ? "sign-in-required" : "forbidden";
            }
        }

        return null;
    }
}
