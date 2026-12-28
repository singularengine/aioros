using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// A flyout a post came from: its content's control was pressed or changed, which the visitor could do only while the
/// browser showed it, so the answer writes it open again (an answer hides every popover and reopens those written open),
/// as Radix's popover stays open while its content is used and as Aioros's date picker keeps its popup after a month.
/// </summary>
internal static class FlyoutPosts
{
    private static readonly AttachedProperty<FlyoutBase?> OwnerProperty = AvaloniaProperty.RegisterAttached<Control, FlyoutBase?>("Owner", typeof(FlyoutPosts));

    private static readonly AttachedProperty<bool> KeptProperty = AvaloniaProperty.RegisterAttached<FlyoutBase, bool>("Kept", typeof(FlyoutPosts));

    /// <summary>Names the flyout whose content is being written, so a post from it is known.</summary>
    public static void Owns(Control content, FlyoutBase flyout) => content.SetValue(OwnerProperty, flyout);

    public static bool Kept(FlyoutBase flyout) => flyout.GetValue(KeptProperty);

    /// <summary>Whether a post kept open a flyout of the window's controls, which only the engine's answer writes open (ENGINE-972).</summary>
    public static bool KeptIn(Visual root) =>
        root.GetVisualDescendants().OfType<Control>().Any(static control => Flyouts(control).Any(static flyout => flyout is not null && Kept(flyout)));

    /// <summary>The flyouts a post kept open whose owners are in a part of the page that is hidden now, with their owners.</summary>
    public static IEnumerable<(Control Owner, FlyoutBase Flyout)> KeptUnder(Control hidden) =>
        hidden.GetSelfAndVisualDescendants().OfType<Control>()
            .SelectMany(static owner => Flyouts(owner).OfType<FlyoutBase>().Where(Kept).Select(flyout => (owner, flyout)));

    private static IEnumerable<FlyoutBase?> Flyouts(Control control) =>
        [control.ContextFlyout, FlyoutBase.GetAttachedFlyout(control), (control as Button)?.Flyout, (control as SplitButton)?.Flyout];

    /// <summary>
    /// Keeps open the flyout whose content holds the control a post pressed or changed, a button running a command
    /// included: Avalonia's <c>Flyout</c> closes only when it is dismissed or hidden (<c>PopupFlyoutBase.Hide</c>), never
    /// on a press inside it, where a <c>MenuFlyout</c>'s and a <c>ContextMenu</c>'s item closes its menu
    /// (<c>DefaultMenuInteractionHandler.Click</c>), which a menu's popover does on the web as well.
    /// </summary>
    public static void From(Control control)
    {
        for (ILogical? node = control; node is not null; node = node.LogicalParent)
        {
            if (node is Control part && part.GetValue(OwnerProperty) is { } flyout)
            {
                flyout.SetValue(KeptProperty, true);
                return;
            }
        }
    }
}
