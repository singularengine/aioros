using Avalonia.Controls;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// The web's focus ring, drawn where Avalonia draws its focus adorner: inside the focused control's bounds
/// (<c>AdornerLayer.ArrangeOverride</c> arranges the adorner at the adorned element's size, and Fluent's
/// <c>SystemControlFocusVisualMargin</c> is 0, Avalonia 12.2.1 <c>src/Avalonia.Controls/Primitives/AdornerLayer.cs:259</c>
/// and <c>src/Avalonia.Themes.Fluent/Controls/AdornerLayer.xaml:4</c>), so no clip of the control's own, nor of an ancestor
/// that holds the control whole, cuts it, as an outline drawn outside the box would be cut by every ancestor whose edge
/// the control touches (<see cref="Clipping"/>).
/// </summary>
internal static class FocusRings
{
    /// <summary>The offset of an outline drawn as the focus ring, inside the box it rings.</summary>
    public const string Inside = "outline-offset:-2px";

    /// <summary>
    /// Whether the control draws no focus ring: its <c>FocusAdorner</c> is set to none, by itself or its theme, which
    /// Avalonia reads before the adorner layer's default (<c>Control.OnGotFocus</c>, Avalonia 12.2.1
    /// <c>src/Avalonia.Controls/Control.cs:406-408</c>, takes the control's template when it is set and the layer's
    /// <c>DefaultFocusAdorner</c> otherwise), so an adorner that is unset is the default ring, not none.
    /// </summary>
    public static bool Hidden(Control control) => control.IsSet(Control.FocusAdornerProperty) && control.FocusAdorner is null;
}
