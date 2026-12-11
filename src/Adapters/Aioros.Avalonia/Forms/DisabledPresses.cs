using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// Whether a post's press of a control runs nothing because the control is disabled: its own <c>IsEnabled</c> is false,
/// the element it inherits its enabled state from is disabled, or a menu item's parent item is, as the browser sends no
/// disabled button and the desktop control takes no click (ENGINE-505, SSR-491). A command that cannot execute is left
/// to the command's own check, which runs nothing either.
/// </summary>
internal static class DisabledPresses
{
    public static bool Refuses(Control control) =>
        !control.IsEnabled || control.GetVisualParent() is InputElement { IsEffectivelyEnabled: false }
        || (control is MenuItem && control.GetLogicalAncestors().OfType<MenuItem>().Any(static parent => !parent.IsEnabled));
}
