using Aioros.Pages;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Hosting;

/// <summary>
/// Reports, once at startup, each page whose own <c>[Authorize]</c> a convention lifts (<c>AllowAnonymousToFolder</c>,
/// <c>AllowAnonymousToPage</c>), as <c>AIOROS056</c> reports an <c>[Authorize]</c> that an <c>[AllowAnonymous]</c> cancels.
/// The conventions are code run in <c>MapAioros</c>, so only the composed app knows which pages they cover.
/// </summary>
internal static partial class LiftedAccess
{
    public const string Category = "Aioros.Pages.Access";

    public static void Report(ILogger log, PageConventions conventions, IEnumerable<PageDefinition> pages, IEnumerable<PageDefinition> specials)
    {
        foreach (var (page, special) in pages.Select(static page => (page, false)).Concat(specials.Select(static page => (page, true))))
        {
            foreach (var convention in conventions.Lifting(page, special))
            {
                Lifted(log, convention, page.Route, page.Source, string.Join(", ", page.Access.Select(Written)));
            }
        }
    }

    private static string Written(PageAccess access)
    {
        string[] named = [.. new[] { ("Policy", access.Policy), ("Roles", access.Roles), ("AuthenticationSchemes", access.AuthenticationSchemes) }
            .Where(static pair => pair.Item2 is not null)
            .Select(static pair => pair.Item1 + " = \"" + pair.Item2 + "\"")];
        return named.Length == 0 ? "[Authorize]" : "[Authorize(" + string.Join(", ", named) + ")]";
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Convention} opens {Route} ({Source}) to anonymous visitors, lifting its own {Rules}: remove that [Authorize] if the page is meant to be open, or narrow the convention so it no longer covers the page")]
    private static partial void Lifted(ILogger log, string convention, string route, string source, string rules);
}
