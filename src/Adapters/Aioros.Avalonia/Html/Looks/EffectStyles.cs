using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// A visual's effect and opacity mask as CSS: a blur or a drop shadow as the <c>filter</c> Skia draws (MEDIA-43), and an
/// opacity mask as a <c>mask</c> of the brush's paint over the box (MEDIA-44).
/// </summary>
internal static class EffectStyles
{
    public static void Append(System.Text.StringBuilder style, Control control, IReadOnlySet<string> animated)
    {
        if (!animated.Contains("filter") && Filter(control.Effect) is { } filter)
        {
            style.Append(CultureInfo.InvariantCulture, $"filter:{filter};");
        }

        if (Masked(control) is { } masked && Mask(masked, BoxStyles.Sized(control)) is { } mask)
        {
            style.Append(CultureInfo.InvariantCulture, $"mask:{mask};");
        }

        if (!BoundClip(control) && ClipPath(control.Clip) is { } clip)
        {
            style.Append(CultureInfo.InvariantCulture, $"clip-path:{clip};");
        }
    }

    /// <summary>Whether the control's clip geometry is bound (through a binding or a <c>MultiBinding</c>), so its inline style writes it.</summary>
    public static bool BoundClip(Control control) =>
        BindingOperations.GetBindingExpressionBase(control, Visual.ClipProperty) is { } expression && !Plans.BindingSources.IsConstant(expression, control);

    /// <summary>
    /// A clip geometry as the CSS <c>clip-path</c> that clips the box to it, in the box's own coordinates as Avalonia's clip
    /// is in the visual's (<c>path('M0 440 L0 200 C...')</c>, an ellipse as its outline), or null for none.
    /// </summary>
    public static string? ClipPath(object? geometry) => geometry switch
    {
        EllipseGeometry { Transform: null } ellipse => Ellipse(ellipse.Rect != default ? ellipse.Rect : new Rect(ellipse.Center.X - ellipse.RadiusX, ellipse.Center.Y - ellipse.RadiusY, 2 * ellipse.RadiusX, 2 * ellipse.RadiusY)),
        Geometry clip when Vectors.SkiaGeometry.Path(clip) is { } path => $"path({(path.EvenOdd ? "evenodd," : string.Empty)}'{path.Data}')",
        _ => null,
    };

    /// <summary>
    /// An effect as a CSS filter function, its blur the sigma Skia blurs with (<c>0.288675 × radius + 0.5</c>, Avalonia's
    /// <c>SkBlurRadiusToSigma</c>), which <c>blur()</c> takes as its deviation and <c>drop-shadow()</c> as half its radius;
    /// a shadow's color takes the effect's opacity in its alpha, as Skia's does. None for no effect or a blur of radius 0.
    /// </summary>
    public static string? Filter(IEffect? effect) => effect switch
    {
        BlurEffect blur when Plans.LocalBindings.IsBound(blur, BlurEffect.RadiusProperty) => $"blur(var({BoundBlur}))",
        IBlurEffect { Radius: > 0 } blur => $"blur({CssValues.Px(Sigma(blur.Radius))})",
        IDropShadowEffect shadow => string.Create(
            CultureInfo.InvariantCulture,
            $"drop-shadow({CssValues.Px(shadow.OffsetX)} {CssValues.Px(shadow.OffsetY)} {CssValues.Px(2 * Sigma(shadow.BlurRadius))} {CssValues.Color(Color.FromArgb((byte)Math.Clamp(shadow.Color.A * shadow.Opacity, 0, 255), shadow.Color.R, shadow.Color.G, shadow.Color.B))})"),
        _ => null,
    };

    private static string Ellipse(Rect bounds) =>
        string.Create(CultureInfo.InvariantCulture, $"ellipse({CssValues.Px(bounds.Width / 2)} {CssValues.Px(bounds.Height / 2)} at {CssValues.Px(bounds.Center.X)} {CssValues.Px(bounds.Center.Y)})");

    /// <summary>The custom property a bound blur's deviation is written to in the element's inline style, which its filter reads.</summary>
    public const string BoundBlur = "--aioros-blur";

    /// <summary>A bound clip geometry as its clip path, and a blur's bound radius as the deviation its filter reads (<see cref="BoundBlur"/>).</summary>
    public static IEnumerable<InlineSlot> Slots(Control control)
    {
        if (BoundClip(control))
        {
            yield return new InlineSlot("clip-path", Visual.ClipProperty, Plans.ValueFormat.ClipPath, string.Empty);
        }

        if (control.Effect is BlurEffect blur && Plans.LocalBindings.IsBound(blur, BlurEffect.RadiusProperty))
        {
            yield return new InlineSlot(BoundBlur, BlurEffect.RadiusProperty, Plans.ValueFormat.BlurSigma, "px") { Target = blur };
        }
    }

    /// <summary>The deviation Skia blurs a radius with.</summary>
    public static double Sigma(double radius) => radius <= 0 ? 0 : (0.288675f * (float)radius) + 0.5f;

    /// <summary>The control's opacity mask as the layers of a CSS <c>mask</c>: the brush's paint placed on the box, a solid color as a flat gradient.</summary>
    private static string? Mask(Control control, Size size) => control.OpacityMask switch
    {
        null => null,
        ISolidColorBrush => CssValues.Brush(control.OpacityMask) is { } color ? $"linear-gradient({color},{color})" : "linear-gradient(transparent,transparent)",
        var brush => CssGradients.Of(brush, size) ?? ImageFills.Of(brush, size),
    };

    /// <summary>
    /// The control whose opacity mask the control's element carries: its own, unless it moves to the text it holds
    /// (<see cref="Text"/>); its parent's, when the parent's moves to it; none otherwise.
    /// </summary>
    private static Control? Masked(Control control) =>
        control.OpacityMask is not null ? Text(control) is null ? control : null
        : control is TextBlock && control.GetVisualParent() is Control parent && ReferenceEquals(Text(parent), control) ? parent : null;

    /// <summary>
    /// The text a masked control's mask is placed on: Avalonia maps the mask's relative units to the bounds of what the
    /// visual and its descendants draw (<c>ServerCompositionVisual.Render</c> pushes the mask over <c>_subTreeBounds</c>,
    /// the union of its own drawing and its children's), so a box that draws nothing around one text fades over the
    /// text's lines, not over the box (MEDIA-281). Such a box (a border or a panel with no background, border or shadow)
    /// holding a single text with no background or padding carries no mask, and the text's element, as tall and as wide as
    /// its lines, carries it; null for any other control.
    /// </summary>
    public static TextBlock? Text(Control control) =>
        control.OpacityMask is not null && !Draws(control) && control.GetVisualChildren().OfType<Control>().Where(static child => child.IsVisible).ToList() is [TextBlock { Background: null, Padding: var padding } text]
        && padding == default ? text : null;

    /// <summary>
    /// Why the web places a control's opacity mask over another rectangle than Avalonia: the control draws nothing of its
    /// own and what its children draw covers less than its box, other than the one text <see cref="Text"/> places it on;
    /// the web maps the mask to the box. Null when the two agree.
    /// </summary>
    public static string? Unmapped(Control control)
    {
        if (control.OpacityMask is null or ISolidColorBrush || Draws(control) || Text(control) is not null)
        {
            return null;
        }

        return control.GetVisualChildren().OfType<Control>().Any(Covers)
            ? null
            : $"the OpacityMask of a {control.GetType().Name} that draws nothing of its own is mapped by Avalonia to the bounds of what its children draw and by the web to its box, so its fade lands elsewhere: give it a Background, or mask what it holds";
    }

    /// <summary>
    /// Whether a child draws over the whole box it is in: it stretches both ways with no size of its own and draws its own
    /// box (an image, a shape, a control, a box with a background), or it is a box that draws nothing, not a stack, holding such a child.
    /// </summary>
    private static bool Covers(Control child) =>
        child.IsVisible && child.HorizontalAlignment == global::Avalonia.Layout.HorizontalAlignment.Stretch && child.VerticalAlignment == global::Avalonia.Layout.VerticalAlignment.Stretch
        && double.IsNaN(child.Width) && double.IsNaN(child.Height) && child is not TextBlock
        && (Draws(child) || (child is not StackPanel && child.GetVisualChildren().OfType<Control>().Any(Covers)));

    /// <summary>Whether a box that holds others draws anything of its own.</summary>
    private static bool Draws(Control control) => control switch
    {
        Border border => border.Background is not null || (border.BorderBrush is not null && border.BorderThickness != default) || border.BoxShadow.Count > 0,
        Panel panel => panel.Background is not null,
        _ => true,
    };

    /// <summary>
    /// The size of a text that carries its parent's mask, written after its place in its parent: its lines, from the top, as wide as its widest line where it fills
    /// its parent's width, placed as its alignment places its lines, as Avalonia's <c>TextBlock</c> draws them in its bounds.
    /// </summary>
    public static string Lines(Control text) =>
        text is not TextBlock || Masked(text) is not { } masked || ReferenceEquals(masked, text) ? string.Empty
        : "flex:none;height:fit-content;align-self:flex-start;"
        + (double.IsNaN(text.Width) && text.HorizontalAlignment == global::Avalonia.Layout.HorizontalAlignment.Stretch
            ? "width:fit-content;max-width:100%;" + (((TextBlock)text).TextAlignment switch
            {
                TextAlignment.Center => "margin-inline:auto;",
                TextAlignment.Right => "margin-left:auto;",
                TextAlignment.End => "margin-inline-start:auto;",
                _ => string.Empty,
            })
            : string.Empty);
}
