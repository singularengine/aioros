using Aioros.Pages;
using Aioros.Runtime.Functions;

namespace Aioros.Targets.Ssr.Hosting;

/// <summary>
/// Refuses to start a website that holds an access rule the build could not read: <c>AIOROS058</c> reports it at build
/// time, and this keeps a suppressed error from serving the page or the function under a weaker rule, as
/// <see cref="ClientLoaderRefusal"/> does for a suppressed <c>AIOROS054</c>.
/// </summary>
internal static class UnreadableAccessRefusal
{
    public static void Check(IEnumerable<PageDefinition> pages)
    {
        foreach (var page in pages)
        {
            if (page.Access.Concat(page.Views.SelectMany(static view => view.View.Access)).FirstOrDefault(static rule => rule.Unreadable is not null) is { } rule)
            {
                throw Refused($"'{page.Route}'", rule.Unreadable!);
            }
        }
    }

    public static void Check(IEnumerable<ServerFunctionGroup> groups)
    {
        foreach (var group in groups)
        {
            foreach (var route in group.Routes)
            {
                if (route.Access.FirstOrDefault(static rule => rule.Unreadable is not null) is { } rule)
                {
                    throw Refused($"the server function '/_sf/{group.Group}/{route.Name}'", rule.Unreadable!);
                }
            }
        }
    }

    private static InvalidOperationException Refused(string what, string reason) =>
        new($"The website cannot serve {what}: one of its access rules could not be read when the app was built, because {reason} (AIOROS058). "
            + "Serving it would admit callers that rule may refuse, so set the rule's policy, roles and authentication schemes with constants, or use [Authorize] itself, and build again.");
}
