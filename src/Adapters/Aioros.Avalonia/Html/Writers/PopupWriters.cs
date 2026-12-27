using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A popup the page declares itself (not a part of a control's template, which its control writes), written where it
/// stands as an anchored popover, as the web shows a floating surface (Radix Popover, the HTML <c>popover</c> attribute
/// with CSS anchor positioning): its target's element (its <c>PlacementTarget</c>, else the control that holds it, as
/// Avalonia places it) carries the popup's anchor name, the popover takes it as its <c>position-anchor</c> and is placed
/// as Avalonia's positioner places the popup (<see cref="Placements"/>), open in every answer while the popup is open
/// (<c>data-aioros-open</c>, which the framework's script shows) and closed otherwise, light dismissed only when the popup
/// is. Its content is the popup's child as Avalonia laid it out in its host, or realized for the time it is written when
/// the popup is closed (<see cref="Probes"/>). So a popup the page's code moves to another target opens on it, as on the
/// desktop, and is never one post's fading notice.
/// </summary>
internal static class PopupWriters
{
    public static bool Writes(Popup popup) => popup.TemplatedParent is null;

    /// <summary>The control a popup is placed on: its placement target, else the control that holds it.</summary>
    public static Control? Target(Popup popup) => popup.PlacementTarget ?? popup.FindLogicalAncestorOfType<Control>();

    /// <summary>Whether a control shows the child of a popup this writer writes, or is inside one, which no post writes as a notice.</summary>
    public static bool Hosts(Control control) =>
        control.GetSelfAndVisualAncestors().Any(static part => part is ContentControl { Content: Control { Parent: Popup popup } } && Writes(popup));

    public static void Write(HtmlContext context, Popup popup, ParentKind parent)
    {
        if (popup.Child is not { } child || Target(popup) is not { } target)
        {
            return;
        }

        if (context.Plan.Planning && (InItem(popup) || InItem(target)))
        {
            context.Plan.Fail("a Popup in or placed on a list's item");
        }

        var anchor = context.PopupAnchors.GetValueOrDefault(popup) ?? "--aioros-popup0";
        context.Sheet.AddRule("fly", FlyoutWriters.FlyCss);
        var kind = popup.IsLightDismissEnabled ? "auto" : "manual";
        var open = popup.IsOpen ? " data-aioros-open" : string.Empty;
        context.Plan.Literal($"<div popover=\"{kind}\"{OutsidePresses.Of(context, popup)} class=\"fly\"{open} style=\"position-anchor:{anchor};{Placements.Of(popup)}\">");
        if (popup.IsOpen && child.IsAttachedToVisualTree())
        {
            context.Write(child, ParentKind.Column);
        }
        else
        {
            Lent(context, popup, child, target);
        }

        context.Plan.Literal("</div>");
    }

    private static void Lent(HtmlContext context, Popup popup, Control child, Control target)
    {
        popup.Child = null;
        try
        {
            Probes.With(target, child, surface =>
            {
                if (surface is not null)
                {
                    context.Write(surface, ParentKind.Column);
                }
            });
        }
        finally
        {
            popup.Child = child;
        }
    }

    /// <summary>
    /// Names the page's own popups by their order in it, before it is written, and gives each control a popup is placed on
    /// the names of its popups, which its element carries as its <c>anchor-name</c>.
    /// </summary>
    public static void Name(HtmlContext context, Control root)
    {
        var top = (Visual?)TopLevel.GetTopLevel(root) ?? root;
        var count = 0;
        foreach (var popup in top.GetVisualDescendants().OfType<Popup>().Where(Writes))
        {
            var name = "--aioros-popup" + (++count).ToString(CultureInfo.InvariantCulture);
            context.PopupAnchors[popup] = name;
            if (Target(popup) is { } target)
            {
                context.PopupAnchors[target] = context.PopupAnchors.TryGetValue(target, out var names) ? names + "," + name : name;
            }
        }
    }

    private static bool InItem(Control control) => control.GetVisualAncestors().OfType<Panel>().Any(static panel => panel.IsItemsHost);
}
