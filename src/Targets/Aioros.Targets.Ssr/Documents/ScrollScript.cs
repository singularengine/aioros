using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Documents;

/// <summary>
/// The scroll module of the framework's script, loaded only by pages holding a button that scrolls a viewer to its end
/// (<c>data-aioros-scrolls</c>, Aioros.Cosmo's message scroller): a click scrolls the viewer the button names (the
/// nearest <c>data-aioros-scroll-name</c> around it) to its end, smoothly and with no request, and the button carries
/// <c>data-aioros-at-end</c>, which hides it, while that viewer is at its end, kept up to date as the viewer scrolls and
/// as it or its content changes size, as shadcn/ui's scroll-to-end button is active only away from the end. A following
/// viewer (<c>data-aioros-follow</c>) that was at its end when its content grows is brought back to it, as
/// <c>use-stick-to-bottom</c> re-pins the end, where the browser's scroll anchoring would keep the old content in view.
/// A viewer whose offset the model gives (<c>data-aioros-offset</c>) is scrolled there when the page loads and whenever
/// an answer changes it, as Avalonia's bound <c>ScrollViewer.Offset</c> scrolls only when its value changes. An element
/// the page's code brought into view (<c>data-aioros-into-view</c>), and the checked item of a list that scrolls to its
/// selection (<c>data-aioros-autoscroll</c>) as the page loads and as it changes, is brought into view by Avalonia's least
/// scroll in the nearest viewer that has to move (LAYOUT-130, LAYOUT-131). A viewer the page's code keeps at another's
/// offset (<c>data-aioros-follows</c>) stands at the scroll of the one it names (<c>data-aioros-leads</c>) on its axes, on
/// load and as that one scrolls (HANDLERS-23). The thumb
/// a shell's viewer overlays (<c>vo</c>) drags it and its track pages it by its height, as Fluent's scroll bar does.
/// </summary>
public static class ScrollScript
{
    public const string Prefix = "/_aioros/scroll/";

    private static readonly ScriptModule Module = new(Prefix, ScriptSources.Read("scroll"));

    /// <summary>The module's source, as it is served.</summary>
    public static ReadOnlyMemory<byte> Bytes => Module.Bytes;

    public static string Path => Module.Path;

    public static Task ServeAsync(HttpContext http, string name) => Module.ServeAsync(http, name);
}
