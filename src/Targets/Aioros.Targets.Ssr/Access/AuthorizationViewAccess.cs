using System.Collections.Immutable;
using System.Security.Claims;
using Aioros.Pages;
using Aioros.Runtime.Pages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Access;

/// <summary>
/// Decides whether a visitor may see an embedded view with ASP.NET Core's authorization, as a page's access is decided:
/// the view's <c>[Authorize]</c> rules combined into one policy and judged for the request's user with the schemes they
/// name. Outside a request, a rule naming schemes or one the build could not read refuses; without the authorization
/// services, the defaults of <see cref="ViewAccess"/> apply.
/// </summary>
public sealed class AuthorizationViewAccess : IViewAccess
{
    public async ValueTask<bool> AllowsAsync(IServiceProvider services, ClaimsPrincipal user, ImmutableArray<PageAccess> rules, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(user);
        if (rules.Any(static rule => rule.Unreadable is not null))
        {
            return false;
        }

        if (services.GetService<Microsoft.AspNetCore.Http.IHttpContextAccessor>()?.HttpContext is { } http && ReferenceEquals(http.User, user))
        {
            return await AccessRules.RefusedAsync(http, rules) is null;
        }

        if (user.Identity?.IsAuthenticated != true || rules.Any(static rule => rule.AuthenticationSchemes is not null))
        {
            return false;
        }

        if (services.GetService<IAuthorizationPolicyProvider>() is not { } policies || services.GetService<IAuthorizationService>() is not { } authorization)
        {
            return ViewAccess.Holds(user, rules);
        }

        var policy = await AuthorizationPolicy.CombineAsync(policies, rules.Select(static rule => AccessRules.Authorize(rule.Policy, rule.Roles, null)));
        return policy is null || (await authorization.AuthorizeAsync(user, policy)).Succeeded;
    }
}
