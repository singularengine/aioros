using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Vectors;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A <see cref="Canvas"/> as one <c>&lt;svg&gt;</c> at the canvas size, without a view box, so user units are CSS pixels
/// as in Avalonia: each child is placed where the canvas arranges it (<c>Canvas.Left</c>/<c>Top</c>, else
/// <c>Right</c>/<c>Bottom</c>, else 0), in <c>ZIndex</c> order, with its opacity and render transform; a shape is the
/// element of its rendered geometry (its stretch and its size applied) and any other control is written in a
/// <c>&lt;foreignObject&gt;</c> at its arranged bounds, unless the canvas is part of a control template, where the control's
/// code places its children at run time (Ursa's <c>Marquee</c> moves its content on a timer) and no position is the page's.
/// </summary>
internal static class CanvasWriters
{
    public static void WriteCanvas(HtmlContext context, Canvas canvas, ParentKind parent)
    {
        var filled = Filled(canvas, parent);
        var size = LayOut(canvas, filled);
        var style = context.Box(canvas, parent);
        style.Append(canvas.ClipToBounds ? "display:block;" : "display:block;overflow:visible;");
        var background = CssValues.Paint(canvas.Background, size);
        style.Append(background is not null ? $"background:{background};" : "pointer-events:none;");
        style.Append(filled.Width ? "width:100%;" : string.Empty);
        style.Append(filled.Height && parent != ParentKind.Single ? "height:100%;" : string.Empty);
        style.Append(background is null && !canvas.ClipToBounds ? Drawn(canvas, filled) : string.Empty);
        context.Plan.Literal($"<svg width=\"{CssValues.Num(size.Width)}\" height=\"{CssValues.Num(size.Height)}\" class=\"{context.Classes(canvas, null, style)}\">");
        var paints = new SvgPaints();
        foreach (var child in canvas.Children.Where(child => child.IsVisible).OrderBy(child => child.ZIndex))
        {
            if (child is Shape shape)
            {
                WriteShape(context, shape, paints);
            }
            else if (canvas.TemplatedParent is null)
            {
                var bounds = child.Bounds;
                context.Plan.Literal($"<foreignObject x=\"{CssValues.Num(bounds.X)}\" y=\"{CssValues.Num(bounds.Y)}\" width=\"{CssValues.Num(bounds.Width)}\" height=\"{CssValues.Num(bounds.Height)}\" overflow=\"visible\">");
                context.Write(child, ParentKind.Single);
                context.Plan.Literal("</foreignObject>");
            }
        }

        context.Plan.Literal($"{paints.Defs}</svg>");
    }

    /// <summary>
    /// The sides an unsized canvas fills: its width when it stretches across its parent, its height when it stretches in a
    /// cell whose height the parent sets (a grid's, a panel's, a dock's) or as a decorator's only child, where Avalonia
    /// arranges it at the cell's size.
    /// </summary>
    private static (bool Width, bool Height) Filled(Canvas canvas, ParentKind parent) =>
        (double.IsNaN(canvas.Width) && canvas.HorizontalAlignment == HorizontalAlignment.Stretch,
         double.IsNaN(canvas.Height) && canvas.VerticalAlignment == VerticalAlignment.Stretch && parent is ParentKind.Grid or ParentKind.Overlay or ParentKind.Dock or ParentKind.Uniform or ParentKind.Single);

    /// <summary>
    /// The size of a side Avalonia gives no size (an unsized canvas measures nothing), drawn: SVG draws nothing of an
    /// <c>&lt;svg&gt;</c> with no width or no height, where Avalonia draws the children of an empty canvas around it, so that
    /// side is one pixel taken back by its margin, which leaves the layout as it was.
    /// </summary>
    private static string Drawn(Canvas canvas, (bool Width, bool Height) filled) =>
        (double.IsNaN(canvas.Width) && !filled.Width ? $"width:1px;margin-right:{CssValues.Px(canvas.Margin.Right - 1)};" : string.Empty)
        + (double.IsNaN(canvas.Height) && !filled.Height ? $"height:1px;margin-bottom:{CssValues.Px(canvas.Margin.Bottom - 1)};" : string.Empty);

    /// <summary>The canvas's size, laid out again at it: its own, or where it fills a side, the size the page's layout arranged it at.</summary>
    private static Size LayOut(Canvas canvas, (bool Width, bool Height) filled)
    {
        var size = new Size(
            double.IsNaN(canvas.Width) ? (filled.Width ? canvas.Bounds.Width : 0) : canvas.Width,
            double.IsNaN(canvas.Height) ? (filled.Height ? canvas.Bounds.Height : 0) : canvas.Height);
        canvas.Measure(size);
        canvas.Arrange(new Rect(size));
        return size;
    }

    private static void WriteShape(HtmlContext context, Shape shape, SvgPaints paints)
    {
        var pointed = shape is Polyline or Polygon && shape.Stretch == Stretch.None;
        ShapeWriters.FailWhenBound(context, shape, pointsFollow: pointed);
        var motion = new StringBuilder();
        var animated = MotionStyles.Append(shape, motion, context.Sheet);
        var moving = motion.Length > 0;
        var placement = moving ? Moving(context, shape, motion, animated) : Placement(shape);
        context.Plan.Literal(moving ? $"<g{Position(shape.Bounds)}>" : string.Empty);
        if (pointed)
        {
            var (tag, points, rule) = shape is Polyline polyline ? ("polyline", Polyline.PointsProperty, polyline.FillRule) : ("polygon", Polygon.PointsProperty, ((Polygon)shape).FillRule);
            context.Plan.Literal($"<{tag}{placement} points=\"");
            context.Plan.Value(shape, points, ValueFormat.Points);
            context.Plan.Literal($"\"{ShapePaint.Attributes(shape, paints, shape.DefiningGeometry?.Bounds ?? default, Matrix.Identity, rule == FillRule.EvenOdd)}/>");
        }
        else if (ShapeElements.Of(shape.RenderedGeometry, shape.Fill is not null) is { } element)
        {
            context.Plan.Literal(ShapePaint.Markup(shape, element, paints, placement, element.Bounds, Matrix.Identity));
        }

        context.Plan.Literal(moving ? "</g>" : string.Empty);
    }

    /// <summary>
    /// The class of a shape its styles animate or whose changes they ease (MOTION-39): its motion, its opacity and its
    /// render transform as CSS, about <c>RenderTransformOrigin</c> in its own pixels as Avalonia turns it, since a CSS
    /// animation of <c>transform</c> replaces an SVG <c>transform</c> attribute; the shape is placed by the group around it.
    /// </summary>
    private static string Moving(HtmlContext context, Shape shape, StringBuilder style, HashSet<string> animated)
    {
        var origin = shape.RenderTransformOrigin.ToPixels(shape.Bounds.Size);
        style.Append(CultureInfo.InvariantCulture, $"transform-box:view-box;transform-origin:{CssValues.Px(origin.X)} {CssValues.Px(origin.Y)};");
        style.Append(Entrances.Matrix(shape.RenderTransform) is { IsIdentity: false } matrix ? $"transform:{CssValues.Matrix(matrix)};" : string.Empty);
        var opacity = Entrances.Opacity(shape);
        style.Append(opacity < 1 && !animated.Contains("opacity") ? $"opacity:{CssValues.Num(opacity)};" : string.Empty);
        return $" class=\"{context.Classes(shape, null, style)}\"";
    }

    private static string Position(Rect bounds) => bounds.Position == default
        ? string.Empty
        : string.Create(CultureInfo.InvariantCulture, $" transform=\"translate({CssValues.Num(bounds.X)} {CssValues.Num(bounds.Y)})\"");

    private static string Placement(Shape shape)
    {
        var bounds = shape.Bounds;
        var opacity = shape.Opacity < 1 ? string.Create(CultureInfo.InvariantCulture, $" opacity=\"{CssValues.Num(shape.Opacity)}\"") : string.Empty;
        if (shape.RenderTransform is not { } transform || transform.Value.IsIdentity)
        {
            return $"{Position(bounds)}{opacity}";
        }

        var origin = shape.RenderTransformOrigin.ToPixels(bounds.Size);
        var offset = Matrix.CreateTranslation(origin.X, origin.Y);
        var matrix = -offset * transform.Value * offset * Matrix.CreateTranslation(bounds.X, bounds.Y);
        return string.Create(CultureInfo.InvariantCulture, $" transform=\"matrix({CssValues.Num(matrix.M11)} {CssValues.Num(matrix.M12)} {CssValues.Num(matrix.M21)} {CssValues.Num(matrix.M22)} {CssValues.Num(matrix.M31)} {CssValues.Num(matrix.M32)})\"{opacity}");
    }
}
