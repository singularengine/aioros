using System.Globalization;
using Avalonia.Controls;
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
    }

    /// <summary>
    /// An effect as a CSS filter function, its blur the sigma Skia blurs with (<c>0.288675 × radius + 0.5</c>, Avalonia's
    /// <c>SkBlurRadiusToSigma</c>), which <c>blur()</c> takes as its deviation and <c>drop-shadow()</c> as half its radius;
    /// a shadow's color takes the effect's opacity in its alpha, as Skia's does. None for no effect or a blur of radius 0.
    /// </summary>
    public static string? Filter(IEffect? effect) => effect switch
    {
        IBlurEffect { Radius: > 0 } blur => $"blur({CssValues.Px(Sigma(blur.Radius))})",
        IDropShadowEffect shadow => string.Create(
            CultureInfo.InvariantCulture,
            $"drop-shadow({CssValues.Px(shadow.OffsetX)} {CssValues.Px(shadow.OffsetY)} {CssValues.Px(2 * Sigma(shadow.BlurRadius))} {CssValues.Color(Color.FromArgb((byte)Math.Clamp(shadow.Color.A * shadow.Opacity, 0, 255), shadow.Color.R, shadow.Color.G, shadow.Color.B))})"),
        _ => null,
    };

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
