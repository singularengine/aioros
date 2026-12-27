using System.Globalization;
using System.Text;
using Aioros.Runtime.Rendering;

namespace Aioros.Targets.Ssr.Documents;

/// <summary>
/// The name a browser keeps a planned page's template under and asks for a page's dynamics with: the template's
/// fingerprint and its style sheet's, so two pages whose templates match (bodies that are all slots) but whose style
/// sheets differ answer each other with their documents, as Phoenix LiveView reloads a page whose tracked assets
/// changed (SSR-962).
/// </summary>
public static class PlanFingerprints
{
    public static string Of(CompiledPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return Of(page.Plan, page.Css);
    }

    public static string Of(RenderPlan plan, string css)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(css);
        var hash = 14695981039346656037UL;
        foreach (var value in Encoding.UTF8.GetBytes(css))
        {
            hash = (hash ^ value) * 1099511628211UL;
        }

        return plan.Template.Fingerprint + hash.ToString("x16", CultureInfo.InvariantCulture);
    }
}
