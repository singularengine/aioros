using Aioros.Avalonia.Html;
using Aioros.Runtime.Handlers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Diagnostics;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Events;

/// <summary>
/// The discrete input events the app's own code handles on a control (a page's code-behind, a control of the app's), which
/// the browser sends the server so the same handler runs there: each a letter in the control's <c>data-aioros-events</c>,
/// beside the token a post names it by (<c>data-aioros-event</c>), as Phoenix LiveView marks an element with its
/// <c>phx-</c> bindings. Which controls those are is known at build time: the generator names each control the app's code
/// subscribes on (<see cref="HandlerSite"/>), by its place in the app's XAML, which Avalonia's XAML compiler records on it
/// (<c>XamlSourceInfo</c>), by the control's type, or as the descendants of a type picked by their type and class. A handler
/// Avalonia or Aioros adds itself is no site, so it is the browser's to do, and a page whose code handles nothing writes no
/// mark and loads no script.
/// </summary>
internal static class HandledEvents
{
    public const char Viewport = 'v';
    public const char Entered = 'e';
    public const char Exited = 'x';
    public const char Tapped = 't';
    public const char DoubleTapped = 'd';
    public const char Context = 'c';
    public const char KeyUp = 'k';
    public const char Dragged = 'g';
    public const char Dropped = 'o';
    public const char Hovered = 'h';

    /// <summary>The site of a control whose <c>Click</c> the app's code handles: a menu item without a command then posts its press, as a button does.</summary>
    public const char Clicked = 'l';

    /// <summary>The site of a field whose value's change the app's code handles: it posts as it changes and the engine answers it (ENGINE-580).</summary>
    public const char Changed = 'C';

    /// <summary>The site of a control the app's code focuses as the page loads, which the browser focuses as it shows the page.</summary>
    public const char Focused = 'F';

    /// <summary>The site of a scroll viewer the app's code scrolls to its end, which follows its end on the web.</summary>
    public const char FollowsEnd = 'E';

    /// <summary>The site of a page or control whose code brings an element into view, whose posts the engine answers so the code runs on the page it marks (ENGINE-600).</summary>
    public const char IntoView = 'B';

    /// <summary>The width the browser lays out a self-drawn control that stretches with the page at, which the server draws it again at (<see cref="Html.Vectors.DrawnWidths"/>).</summary>
    public const char Drawn = 'w';

    /// <summary>
    /// A press the control's own class answers where it lands, though no code of the app handles it: a click on a color
    /// spectrum, which the server answers with the color at that point (<see cref="Forms.ColorPicks"/>).
    /// </summary>
    public const char Pressed = 'p';

    private const char DropHandled = 'r';

    private const string Order = "vextdckgohw";

    /// <summary>The letters of the events the app's code handles on the control, in a fixed order; empty when it handles none.</summary>
    public static string Of(Control control) =>
        Handled(control) + (control.TemplatedParent is null && Html.Vectors.DrawnWidths.Follows(control) ? Drawn.ToString() : string.Empty)
        + (control is global::Avalonia.Controls.Primitives.ColorSpectrum { IsEffectivelyEnabled: true } ? Pressed.ToString() : string.Empty);

    private static string Handled(Control control)
    {
        if (control.TemplatedParent is not null || HandlerSites.All is not { Count: > 0 } sites)
        {
            return string.Empty;
        }

        var kinds = new HashSet<char>();
        foreach (var site in sites)
        {
            if (site.Kind is not (DropHandled or Hovered) && Order.Contains(site.Kind) && !kinds.Contains(site.Kind) && Matches(site, control) && (site.Kind != Viewport || WebViewports.Listens(control)))
            {
                kinds.Add(site.Kind);
            }
        }

        if (DropsHere(control) && Handling(control, sites) is { Length: > 0 } drags)
        {
            kinds.Add(Dropped);
            if (drags.Contains(Hovered))
            {
                kinds.Add(Hovered);
            }
        }

        return kinds.Count == 0 ? string.Empty : string.Concat(Order.Where(kinds.Contains));
    }

    /// <summary>Whether the app's code makes the call of the site's kind on the control (<see cref="Focused"/>, <see cref="FollowsEnd"/>).</summary>
    public static bool Calls(Control control, char kind) =>
        control.TemplatedParent is null && HandlerSites.All.Any(site => site.Kind == kind && Matches(site, control));

    /// <summary>
    /// The focus the app's code gives the control as the page loads, as HTML states it: <c>autofocus</c>, with
    /// <c>tabindex="-1"</c> on a box the browser does not focus by itself (a page, a panel), as Avalonia focuses a
    /// <c>Focusable</c> control of any kind.
    /// </summary>
    public static string Focus(Control control) =>
        !Calls(control, Focused) ? string.Empty
        : control is UserControl or Panel or Decorator or global::Avalonia.Controls.Presenters.ContentPresenter ? " tabindex=\"-1\" autofocus" : " autofocus";

    /// <summary>Whether the app's code handles the viewport of the control.</summary>
    public static bool WatchesViewport(Control control) =>
        control.TemplatedParent is null && HandlerSites.All.Any(site => site.Kind == Viewport && Matches(site, control));

    /// <summary>Writes the marks of the events the app's code handles on the control, with the token its posts name it by.</summary>
    public static void Write(HtmlContext context, Control control)
    {
        if (Of(control) is not { Length: > 0 } kinds)
        {
            return;
        }

        context.Plan.Literal($" data-aioros-events=\"{kinds}\" data-aioros-event=\"");
        var fixedId = context.Fields.Add(control, button: true);
        context.Plan.Id(button: true, fixedId: fixedId);
        context.Plan.Literal("\"");
    }

    /// <summary>
    /// Whether the control takes drops: it allows them where its parent does not; the lists of <see cref="Controls.Drag"/>
    /// are the framework's own. It is a target of the app's code when it or an ancestor is a control the app's code handles
    /// a drag event on, as a drag event bubbles from the element under the pointer.
    /// </summary>
    private static bool DropsHere(Control control) =>
        DragDrop.GetAllowDrop(control) && !(control.GetVisualParent() is Control parent && DragDrop.GetAllowDrop(parent)) && !Controls.Drag.IsTarget(control);

    /// <summary>The drag events the app's code handles on the control or an ancestor: <c>r</c> for a drop, <c>h</c> for a drag entering, moving over or leaving.</summary>
    private static string Handling(Control control, IReadOnlyCollection<HandlerSite> sites)
    {
        var ancestors = control.GetVisualAncestors().Prepend(control).OfType<Control>().ToList();
        return string.Concat(new[] { DropHandled, Hovered }.Where(kind => sites.Any(site => site.Kind == kind && ancestors.Exists(target => Matches(site, target)))));
    }

    /// <summary>Whether the site names the control: its place in the app's XAML, a control of its type, or a descendant of one picked by type and class.</summary>
    private static bool Matches(HandlerSite site, Control control) => site switch
    {
        { File: { } file } => XamlSourceInfo.GetXamlSourceInfo(control) is { SourceUri: { IsFile: true } uri } info
            && info.LineNumber == site.Line && info.LinePosition == site.Column && SamePath(uri.LocalPath, file),
        { Of: { } of } => of.IsInstanceOfType(control) && (site.Class is null || control.Classes.Contains(site.Class))
            && control.GetLogicalAncestors().Any(site.Owner.IsInstanceOfType),
        _ => site.Owner.IsInstanceOfType(control),
    };

    private static bool SamePath(string recorded, string built) =>
        string.Equals(recorded.Replace('\\', '/'), built.Replace('\\', '/'), StringComparison.Ordinal);
}
