using System.Collections.Immutable;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>Answers the template of a plan (<see cref="PlanTemplate"/>), the statics a script fills with a page's dynamics.</summary>
public static class PlanTemplates
{
    /// <summary>
    /// Answers a plan's template, which never changes for its fingerprint, under the access rules of the pages it belongs to:
    /// to anyone when one of them is public, otherwise to a visitor one of them allows, kept in that browser alone.
    /// </summary>
    public static async Task AnswerAsync(HttpContext http, PlanCache cache, string fingerprint, IReadOnlyDictionary<string, ImmutableArray<PageAccess>> access, IReadOnlyDictionary<string, ImmutableArray<string>>? instant = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(access);
        var rules = cache.Routes(fingerprint).Where(access.ContainsKey).Select(route => access[route]).ToList();
        if (rules.Count == 0 || cache.Template(fingerprint) is not { } plan)
        {
            http.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var shared = rules.Exists(rule => rule.IsEmpty);
        if (!shared && await RefusedAsync(http, rules) is { } refused)
        {
            http.Response.StatusCode = refused;
            return;
        }

        http.Response.ContentType = "application/json";
        http.Response.Headers.CacheControl = shared ? "public, max-age=31536000, immutable" : "private, max-age=31536000, immutable";
        PlanTemplate.Write(http.Response.BodyWriter, plan.Body, InstantAnswers.Buttons(cache.Routes(fingerprint), instant));
        await http.Response.BodyWriter.FlushAsync(http.RequestAborted);
    }

    private static async Task<int?> RefusedAsync(HttpContext http, List<ImmutableArray<PageAccess>> rules)
    {
        int? refused = null;
        foreach (var rule in rules)
        {
            refused = await Access.AccessRules.RefusedAsync(http, rule);
            if (refused is null)
            {
                return null;
            }
        }

        return refused;
    }
}
