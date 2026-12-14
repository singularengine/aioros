using Aioros.Pages;
using Aioros.Runtime.Functions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Access;

/// <summary>
/// Checks <c>[Authorize]</c> rules inside an endpoint that answers an app rather than a browser, so a refusal is a status
/// code and never a redirect to the sign-in page: <c>401</c> when the user is not authenticated, <c>403</c> when the
/// policy combined from the rules fails, nothing when they hold or there are none. The rules are judged as ASP.NET
/// Core's authorization middleware judges an endpoint's: the policy is combined from them, the user is authenticated
/// with the schemes they name (the default scheme's user when none), and the policy evaluator decides. A rule the build
/// could not read refuses everyone. A function without rules and without <c>[AllowAnonymous]</c> is checked against the
/// app's fallback policy instead, as the middleware checks an endpoint without authorization metadata.
/// </summary>
public static class AccessRules
{
    public static Task<int?> RefusedAsync(HttpContext http, IReadOnlyCollection<PageAccess> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return RefusedAsync(http, [.. rules.Select(static rule => (Authorize(rule.Policy, rule.Roles, rule.AuthenticationSchemes), rule.Unreadable))]);
    }

    public static Task<int?> RefusedAsync(HttpContext http, IReadOnlyCollection<ServerFunctionAccess> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return RefusedAsync(http, [.. rules.Select(static rule => (Authorize(rule.Policy, rule.Roles, rule.AuthenticationSchemes), rule.Unreadable))]);
    }

    /// <summary>Whether a page's rules, its layouts' included, admit the request's user, before any of its loaders runs.</summary>
    public static async Task<bool> AdmitsAsync(HttpContext http, PageDefinition page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.Access.IsEmpty || await RefusedAsync(http, page.Access) is null;
    }

    /// <summary>The rule as ASP.NET Core's endpoint metadata holds it.</summary>
    public static AuthorizeAttribute Authorize(string? policy, string? roles, string? schemes) => new() { Policy = policy, Roles = roles, AuthenticationSchemes = schemes };

    public static async Task<int?> FallbackRefusedAsync(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (http.RequestServices.GetService<IAuthorizationPolicyProvider>() is not { } policies || await policies.GetFallbackPolicyAsync() is not { } fallback)
        {
            return null;
        }

        var authorization = http.RequestServices.GetRequiredService<IAuthorizationService>();
        return (await authorization.AuthorizeAsync(http.User, fallback)).Succeeded ? null
            : http.User.Identity?.IsAuthenticated == true ? StatusCodes.Status403Forbidden
            : StatusCodes.Status401Unauthorized;
    }

    private static async Task<int?> RefusedAsync(HttpContext http, List<(AuthorizeAttribute Rule, string? Unreadable)> rules)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (rules.Count == 0)
        {
            return null;
        }

        if (rules.Exists(static rule => rule.Unreadable is not null))
        {
            return StatusCodes.Status403Forbidden;
        }

        if (http.User.Identity?.IsAuthenticated != true && rules.TrueForAll(static rule => string.IsNullOrEmpty(rule.Rule.AuthenticationSchemes)))
        {
            return StatusCodes.Status401Unauthorized;
        }

        var policy = await AuthorizationPolicy.CombineAsync(http.RequestServices.GetRequiredService<IAuthorizationPolicyProvider>(), rules.Select(static rule => rule.Rule));
        if (policy is null)
        {
            return null;
        }

        var evaluator = http.RequestServices.GetService<IPolicyEvaluator>() ?? ActivatorUtilities.CreateInstance<PolicyEvaluator>(http.RequestServices);
        var authenticated = await evaluator.AuthenticateAsync(policy, http);
        var result = await evaluator.AuthorizeAsync(policy, authenticated, http, null);
        return result.Succeeded ? null : result.Challenged ? StatusCodes.Status401Unauthorized : StatusCodes.Status403Forbidden;
    }
}
