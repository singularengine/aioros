using Aioros.Avalonia.Html.Looks;
using Aioros.Markup;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// What a press outside a light-dismissed overlay does, as Avalonia's <c>LightDismissOverlayLayer</c> decides it: the
/// overlay closes and the press reaches nothing under it (<c>data-aioros-outside="close"</c>, Avalonia's default), or it
/// closes and the press goes on to the element under it (<c>"pass"</c>, <c>OverlayDismissEventPassThrough</c>, a
/// context menu's); a press on its <c>OverlayInputPassThroughElement</c> (<c>data-aioros-through</c>, the id of that
/// element) reaches the element and leaves the overlay open. The overlay module of the framework's script acts on the
/// marks; the browser's own light dismiss always lets the press through.
/// </summary>
internal static class OutsidePresses
{
    public const string Closes = " data-aioros-outside=\"close\"";

    public const string Passes = " data-aioros-outside=\"pass\"";

    public static string Of(HtmlContext context, PopupFlyoutBase flyout) => Marks(context, flyout.OverlayDismissEventPassThrough, flyout.OverlayInputPassThroughElement);

    public static string Of(HtmlContext context, Popup popup) =>
        popup.IsLightDismissEnabled ? Marks(context, popup.OverlayDismissEventPassThrough, popup.OverlayInputPassThroughElement) : string.Empty;

    /// <summary>
    /// The marks of a sub-menu, from its item's template popup when it is realized: a menu bar's menu lets a press on the
    /// bar reach it (Fluent's <c>OverlayInputPassThroughElement="{Binding $parent[Menu]}"</c>), and a nested one is not
    /// light dismissed (its popup's <c>IsLightDismissEnabled="False"</c>).
    /// </summary>
    public static string OfSubMenu(HtmlContext context, Popup? popup, MenuItem parent, Control owner) => popup switch
    {
        null => owner is Menu bar && ReferenceEquals(parent.Parent, bar) ? Marks(context, false, bar) : string.Empty,
        _ => Of(context, popup),
    };

    /// <summary>The id a menu bar is written with, which its menus name as the element a press reaches, or nothing.</summary>
    public static string Id(HtmlContext context, Menu menu) =>
        Web.GetId(menu) is null && context.Ids.Of(menu) is { } id ? $" id=\"{id}\"" : string.Empty;

    private static string Marks(HtmlContext context, bool passes, IInputElement? through) =>
        (passes ? Passes : Closes) + (through is Control element && (Web.GetId(element) ?? context.Ids.Of(element)) is { } id ? $" data-aioros-through=\"{CssValues.Encode(id)}\"" : string.Empty);

    /// <summary>
    /// Gives, before the page is written, an id to each element an overlay of the page lets a press reach (its flyouts',
    /// its own popups' and its menu bars'), which it may be written before the overlay names it.
    /// </summary>
    public static void Name(HtmlContext context, Control root)
    {
        var top = (Visual?)TopLevel.GetTopLevel(root) ?? root;
        var count = 0;
        foreach (var element in top.GetSelfAndVisualDescendants().OfType<Control>().SelectMany(Passed).OfType<Control>().Where(element => Web.GetId(element) is null && context.Ids.Of(element) is null))
        {
            context.Ids.Name(element, "aioros-through" + (++count).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    private static IEnumerable<IInputElement?> Passed(Control control)
    {
        if (control is Menu menu)
        {
            yield return menu;
        }

        if (control is Popup popup && PopupWriters.Writes(popup) && popup.IsLightDismissEnabled)
        {
            yield return popup.OverlayInputPassThroughElement;
        }

        foreach (var flyout in new[] { (control as Button)?.Flyout, (control as SplitButton)?.Flyout, FlyoutBase.GetAttachedFlyout(control), control.ContextFlyout }.OfType<PopupFlyoutBase>())
        {
            yield return flyout.OverlayInputPassThroughElement;
        }
    }
}
