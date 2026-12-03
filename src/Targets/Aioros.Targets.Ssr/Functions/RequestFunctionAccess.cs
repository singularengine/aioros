using System.Collections.Immutable;
using Aioros.Runtime.Functions;
using Aioros.Targets.Ssr.Access;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Functions;

/// <summary>
/// Checks a server function's rules for the request a page's command or loader runs in, with the dispatcher's
/// <see cref="AccessRules"/>, so a function called in process is refused as its client would be; outside a request (the
/// desktop running the server in process) there is no signed-in user to check, and nothing is.
/// </summary>
internal sealed class RequestFunctionAccess(IHttpContextAccessor requests) : IFunctionAccess
{
    public async ValueTask CheckAsync(ImmutableArray<ServerFunctionAccess> rules)
    {
        if (requests.HttpContext is { } http && await AccessRules.RefusedAsync(http, [.. rules.Select(static rule => (rule.Policy, rule.Roles))]).ConfigureAwait(false) is { } status)
        {
            throw ServerFunctionFailures.Refused(status);
        }
    }
}
