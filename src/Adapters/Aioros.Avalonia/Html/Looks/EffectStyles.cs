using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;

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

        if (Mask(control) is { } mask)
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

    /// <summary>The deviation Skia blurs a radius with.</summary>
    public static double Sigma(double radius) => radius <= 0 ? 0 : (0.288675f * (float)radius) + 0.5f;

    /// <summary>The control's opacity mask as the layers of a CSS <c>mask</c>: the brush's paint placed on the box, a solid color as a flat gradient.</summary>
    private static string? Mask(Control control) => control.OpacityMask switch
    {
        null => null,
        ISolidColorBrush => CssValues.Brush(control.OpacityMask) is { } color ? $"linear-gradient({color},{color})" : "linear-gradient(transparent,transparent)",
        var brush => CssGradients.Of(brush, BoxStyles.Sized(control)) ?? ImageFills.Of(brush, BoxStyles.Sized(control)),
    };
}
