using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Vectors;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A rounded rectangle painted as SVG whose size a style gives (MEDIA-284): its box follows the style's size, a
/// container query's included, its corners the box's border radius, which clips a 100 by 100 fill stretched over the
/// box as Avalonia stretches the brush's relative points over the bounds, and its solid stroke the box's border, so the
/// corners keep their radii in pixels at every size. A gradient or dashed stroke has no such drawing and is reported.
/// </summary>
internal static class RoundedShapes
{
    /// <summary>Whether the rectangle is rounded and drawn at a style's size, with no stroke or a solid undashed one.</summary>
    public static bool Follows(Shape shape) =>
        shape is Rectangle rectangle && (rectangle.RadiusX > 0 || rectangle.RadiusY > 0) && ShapeWriters.Styled(shape)
        && (shape.Stroke is null || shape.StrokeThickness <= 0 || (shape.Stroke is ISolidColorBrush && shape.StrokeDashArray is not { Count: > 0 }));

    /// <summary>The report of a rounded rectangle at a style's size whose stroke a box's border cannot draw, at its place.</summary>
    public static string? Unfollowed(Shape shape) =>
        shape is Rectangle rectangle && (rectangle.RadiusX > 0 || rectangle.RadiusY > 0) && ShapeWriters.Styled(shape) && !Follows(shape)
            ? $"{(SourcePositions.Of(shape, []) is { } at ? at + ": " : string.Empty)}a rounded Rectangle whose size a style gives, with a gradient or dashed stroke, is drawn as SVG at its compiled size, which a container query's or a state's size does not reach on the web: give it a fixed size, or a solid stroke"
            : null;

    public static void Write(HtmlContext context, Rectangle rectangle, ParentKind parent)
    {
        var paints = new SvgPaints { Follows = true };
        ShapeWriters.FailWhenBound(context, rectangle, paints: paints);
        var stroked = rectangle.Stroke is ISolidColorBrush && rectangle.StrokeThickness > 0;
        var half = stroked ? rectangle.StrokeThickness / 2 : 0;
        var (x, y) = (CssValues.Px(rectangle.RadiusX + half), CssValues.Px(rectangle.RadiusY + half));
        var style = context.Box(rectangle, parent);
        style.Append("flex-shrink:0;overflow:hidden;").Append(x == y ? $"border-radius:{x};" : $"border-radius:{x}/{y};");
        style.Append(stroked ? string.Create(CultureInfo.InvariantCulture, $"border:{CssValues.Px(rectangle.StrokeThickness)} solid {CssValues.Brush(rectangle.Stroke)};") : string.Empty);
        var unit = new Rect(0, 0, 100, 100);
        var fill = paints.Followed(rectangle, Shape.FillProperty) ? paints.FollowedPaint(rectangle, Shape.FillProperty) : paints.Paint(rectangle.Fill, unit, Matrix.Identity);
        context.Plan.Literal("<div");
        context.Root(rectangle, null, style);
        context.Plan.Literal($"><svg width=\"100%\" height=\"100%\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"none\" class=\"{context.Sheet.Class(null, new StringBuilder("display:block;"))}\">");
        paints.Write(context.Plan, $"<rect width=\"100\" height=\"100\" fill=\"{fill ?? "none"}\"/>{paints.Beside()}");
        paints.Write(context.Plan);
        context.Plan.Literal("</svg></div>");
    }
}
