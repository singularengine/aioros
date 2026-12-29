using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// Where the web clips what a control draws, decided in this one place by the control's effective <c>ClipToBounds</c>,
/// whatever gives it: its own value, a style, its template, or its type's default, as Avalonia's compositor reads only the
/// effective value (Avalonia 12.2.1 <c>src/Avalonia.Base/Visual.Composition.cs:141</c> copies <c>ClipToBounds</c> to
/// the composition visual, which <c>ServerCompositionVisual.Render.cs:113</c> clips to its rectangle). <c>TemplatedControl</c>, <c>TextBlock</c>, <c>LayoutTransformControl</c>,
/// <c>Viewbox</c>, <c>RelativePanel</c> and <c>ScrollContentPresenter</c> default to true (Avalonia 12.2.1
/// <c>src/Avalonia.Controls/Primitives/TemplatedControl.cs:133</c>, <c>TextBlock.cs:179</c>,
/// <c>LayoutTransformControl.cs:25</c>, <c>Viewbox.cs:34</c>, <c>RelativePanel.AttachedProperties.cs:11</c>,
/// <c>Presenters/ScrollContentPresenter.cs:111</c>), so every templated control clips its template at its bounds. CSS's
/// <c>overflow:clip</c> clips without making a scroll container, so the box lays out as it did. A focus ring is not cut:
/// Avalonia draws the focus adorner inside the focused control's bounds (<c>AdornerLayer.ArrangeOverride</c> arranges it
/// at the adorned element's size, Fluent's <c>SystemControlFocusVisualMargin</c> is 0), clipped only by its ancestors'
/// clips (<c>AdornerHelper.CalculateAdornerClip</c>), and the web draws its focus outline inside the focused element's
/// box too (<see cref="FocusRings"/>), which no clip of its own or of an ancestor that holds it whole can cut.
/// </summary>
internal static class Clipping
{
    /// <summary>
    /// Whether the web clips what the visual draws to its bounds: wherever Avalonia does, but for the window and the page's
    /// root, whose bounds are the window's: the browser's viewport stands for the window, and a page taller than it scrolls
    /// the document rather than being cut (LAYOUT's viewport criteria, <see cref="Panels.ViewportShells"/>).
    /// </summary>
    public static bool Clips(Visual visual) => visual.ClipToBounds && visual is not TopLevel && (visual as Control)?.Parent is not TopLevel;

    /// <summary>The declarations that clip a control's own box: <c>overflow:clip</c>, and the clip of a shadow it draws inside its clip.</summary>
    public static string Box(Control control) =>
        Clips(control) ? "overflow:clip;" + ShadowClip(control) : string.Empty;

    /// <summary>
    /// The declarations that clip a control written in place of a clipping wrapper it fills (<see cref="FillsWrapper"/>):
    /// the wrapper's box is the control's, so its clip is the control's rectangle, which cuts the control's own shadow too.
    /// </summary>
    public static string InPlace(Control control) => "overflow:clip;" + (ShadowClip(control).Length > 0 ? "clip-path:inset(0);" : string.Empty);

    /// <summary>
    /// Whether a wrapper's only child fills it exactly, so the child's element can stand for the wrapper's box and carry its
    /// clip: it stretches on both axes with no margin and no size of its own, and the wrapper has no padding that the child
    /// would sit inside, as Avalonia arranges a stretched child in its parent's whole slot.
    /// </summary>
    public static bool FillsWrapper(Control wrapper, Control child) =>
        child is { HorizontalAlignment: HorizontalAlignment.Stretch, VerticalAlignment: VerticalAlignment.Stretch }
        && child.Margin == default
        && double.IsNaN(child.Width) && double.IsNaN(child.Height) && child.MinWidth == 0 && child.MinHeight == 0
        && wrapper switch
        {
            Decorator decorator => decorator.Padding == default,
            ContentPresenter presenter => presenter.Padding == default,
            _ => true,
        };

    /// <summary>
    /// The clip of a shadow the control's element casts that Avalonia draws inside the control's clip: a clipping border's
    /// own (Avalonia clips a visual's whole drawing to its bounds, the shadow Skia draws outside the border included), and a
    /// templated control's template root's, a child of the control that its clip cuts, while CSS's <c>overflow</c> clips
    /// only an element's children, never its own shadow.
    /// </summary>
    private static string ShadowClip(Control control) => control switch
    {
        Border border when Shadowed(border, Border.BoxShadowProperty, border.BoxShadow) => $"clip-path:inset(0 round {BoxStyles.Corners(border.CornerRadius)});",
        TemplatedControl templated when Root(templated) is { } root && Shadowed(root, root is Border ? Border.BoxShadowProperty : ContentPresenter.BoxShadowProperty, root is Border border ? border.BoxShadow : ((ContentPresenter)root).BoxShadow) => "clip-path:inset(0);",
        _ => string.Empty,
    };

    private static Control? Root(TemplatedControl control) =>
        control.GetVisualChildren().FirstOrDefault() is Control root && root is Border or ContentPresenter ? root : null;

    private static bool Shadowed(Control part, AvaloniaProperty property, BoxShadows shadows) =>
        shadows.Count > 0 || (part.Transitions ?? []).OfType<global::Avalonia.Animation.TransitionBase>().Any(transition => transition.Property == property);
}
