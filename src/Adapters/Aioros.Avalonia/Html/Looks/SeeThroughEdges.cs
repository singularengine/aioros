using Avalonia;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>The edges whose fill shows through: a shape's translucent stroke and a border whose brush paints nothing.</summary>
internal static class SeeThroughEdges
{
    /// <summary>
    /// A box shape's stroke its fill shows through, transparent or not opaque: Avalonia fills the geometry inset by half
    /// the stroke (<c>Ellipse.DefiningGeometry</c> and <c>Rectangle.DefiningGeometry</c> deflate the bounds by
    /// <c>StrokeThickness / 2</c>) and draws the pen centered on its edge, so the fill reaches half way under the stroke
    /// and the stroke's outer half shows only what is behind (MEDIA-279): the fill clipped to a content box inset by half
    /// the stroke, and the stroke an inset shadow over it, which the browser does not snap to whole pixels as it snaps a
    /// border; an ellipse's solid fill (<paramref name="disc"/>) is a radial gradient over its box instead, its edge
    /// blended over a pixel as Skia blends the geometry's edge. Null for an opaque, dashed or absent stroke, whose border
    /// covers the fill.
    /// </summary>
    public static string? SeeThrough(IBrush? stroke, double thickness, bool dashed, string? disc = null)
    {
        if (thickness <= 0 || stroke is not ISolidColorBrush solid || solid.Color.A * solid.Opacity >= 255 || (dashed && solid.Color.A > 0))
        {
            return null;
        }

        var color = CssValues.Brush(stroke);
        var inset = disc is null
            ? $"padding:{CssValues.Px(thickness / 2)};background-clip:content-box;"
            : $"background:radial-gradient(closest-side,{disc} calc(100% - {CssValues.Px((thickness / 2) + 0.5)}),transparent calc(100% - {CssValues.Px((thickness / 2) - 0.5)}));";
        return inset + (color is null ? string.Empty : $"box-shadow:inset 0 0 0 {CssValues.Px(thickness)} {color};");
    }

    /// <summary>
    /// The background of a border whose brush draws nothing, inset by half its thickness as Avalonia draws it: a uniform
    /// border's background is the rectangle deflated by half the thickness (<c>BorderRenderHelper.Render</c>,
    /// <c>BackgroundSizing.CenterBorder</c> by default), where CSS paints it under the transparent border to the box's
    /// edge; the background is clipped to the padding box and an outline of its color, offset into the border, paints
    /// the inner half (LAYOUT-243). Nothing for an inset under a pixel, which Avalonia draws as an edge of partial
    /// coverage, for a border it draws, or a fill that is not one color.
    /// </summary>
    public static string HalfInset(IBrush? background, IBrush? border, Thickness thickness) =>
        thickness.IsUniform && thickness.Top >= 2 && Unpainted(border) && CssValues.Brush(background) is { } fill
            ? $"background-clip:padding-box;outline:{CssValues.Px(thickness.Top / 2)} solid {fill};outline-offset:{CssValues.Px(-thickness.Top)};"
            : string.Empty;

    private static bool Unpainted(IBrush? brush) => brush is null || (brush is ISolidColorBrush solid && solid.Color.A * solid.Opacity == 0);
}
