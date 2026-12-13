using Aioros.Pages;

namespace Aioros.Targets.Ssr.Hosting;

/// <summary>
/// Refuses to start a website that would run a client loader: one beside a page the web renders, a layout or a view. A
/// client loader runs on the user's machine only; <c>AIOROS054</c> reports it at build time, and this keeps a suppressed
/// error from making the website run workstation code, as <c>/_data</c> never runs one either.
/// </summary>
internal static class ClientLoaderRefusal
{
    public static void Check(IEnumerable<PageDefinition> pages)
    {
        foreach (var page in pages)
        {
            var source = page.Layouts.FirstOrDefault(static layout => layout.Loader is { Local: true })?.Source
                ?? page.Views.FirstOrDefault(static view => view.View.Loader is { Local: true })?.View.Source
                ?? (!page.NativeOnly && page.Loader is { Local: true } ? page.Source : null);
            if (source is not null)
            {
                throw new InvalidOperationException(
                    $"The website cannot serve '{page.Route}': '{source}' has a client loader, which runs on the user's machine only, never on the website (AIOROS054). "
                    + "Mark the page a:Page.Platforms=\"Desktop\" when only the desktop shows it, or rename the loader's file Page.Loader.cs (Layout.Loader.cs, View.Loader.cs) to load its data on the server.");
            }
        }
    }
}
