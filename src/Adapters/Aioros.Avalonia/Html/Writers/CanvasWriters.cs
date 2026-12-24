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
/// A <see cref="Canvas"/> as a box at the size Avalonia arranges it at, none on a side it gives no size, holding one
/// <c>&lt;svg&gt;</c> over what its children draw, the canvas's own area and every child's painted bounds (outside the
/// canvas too, as Avalonia draws them), whose view box starts where that area does so user units are the canvas's CSS
/// pixels as in Avalonia: each child is placed where the canvas arranges it (<c>Canvas.Left</c>/<c>Top</c>, else
/// <c>Right</c>/<c>Bottom</c>, else 0), in <c>ZIndex</c> order, with its opacity and render transform; a shape is the
/// element of its rendered geometry (its stretch and its size applied) and any other control is written in a
/// <c>&lt;foreignObject&gt;</c> at its arranged bounds, unless the canvas is part of a control template, where the control's
/// code places its children at run time (Ursa's <c>Marquee</c> moves its content on a timer) and no position is the page's.
/// </summary>
internal static class CanvasWriters
{
    private const string Hit = "cvh";

    public static void WriteCanvas(HtmlContext context, Canvas canvas, ParentKind parent)
    {
        var filled = Filled(canvas, parent);
        var size = LayOut(canvas, filled);
        var children = canvas.Children.Where(child => child.IsVisible && (child is Shape || canvas.TemplatedParent is null)).OrderBy(child => child.ZIndex).ToList();
        var background = CssValues.Paint(canvas.Background, size);
        var style = context.Box(canvas, parent);
        style.Append("display:flow-root;contain:size;");
        style.Append(canvas.ClipToBounds && !style.ToString().Contains("overflow:hidden", StringComparison.Ordinal) ? "overflow:hidden;" : string.Empty);
        style.Append(background is not null ? $"background:{background};" : "pointer-events:none;");
        style.Append(Sized(canvas, parent, filled));
        context.Plan.Literal($"<div class=\"{context.Classes(canvas, null, style)}\">");
        if (children.Count > 0 && Drawn(size, children) is { } area)
        {
            WriteDrawing(context, children, area, background is not null);
        }

        context.Plan.Literal("</div>");
    }

    /// <summary>
    /// The drawing: an <c>&lt;svg&gt;</c> over the area, in the canvas's flow so the page paints it in its order as Avalonia
    /// does (a positioned one would paint over the siblings after the canvas), its margins placing it where the area starts
    /// in a box whose size is the canvas's alone (<c>contain:size</c>, as an unsized canvas measures nothing). In a canvas
    /// with a background it lets the pointer through to the canvas's box and its children take it back, as Avalonia
    /// hit-tests that canvas on its own bounds and its children on theirs, where an <c>&lt;svg&gt;</c> in HTML is hit on its
    /// whole box.
    /// </summary>
    private static void WriteDrawing(HtmlContext context, List<Control> children, Rect area, bool hit)
    {
        var placed = new StringBuilder(area.Position == default ? "display:block;overflow:visible;" : $"display:block;margin:{CssValues.Px(area.Y)} 0 0 {CssValues.Px(area.X)};overflow:visible;");
        if (hit)
        {
            context.Sheet.AddRule(Hit, $".{Hit}{{pointer-events:none}}.{Hit}>*{{pointer-events:auto}}\n");
        }

        var view = area.Position == default ? string.Empty : $" viewBox=\"{CssValues.Num(area.X)} {CssValues.Num(area.Y)} {CssValues.Num(area.Width)} {CssValues.Num(area.Height)}\"";
        context.Plan.Literal($"<svg width=\"{CssValues.Num(area.Width)}\" height=\"{CssValues.Num(area.Height)}\"{view} class=\"{context.Sheet.Class(hit ? Hit : null, placed)}\">");
        var paints = new SvgPaints();
        foreach (var child in children)
        {
            if (child is Shape shape)
            {
                WriteShape(context, shape, paints);
            }
            else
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
    /// The sides the canvas's box takes the size of: what it fills, and no size on a side Avalonia gives none, as an unsized
    /// canvas measures nothing (an explicit size is the box's own).
    /// </summary>
    private static string Sized(Canvas canvas, ParentKind parent, (bool Width, bool Height) filled) =>
        (filled.Width ? "width:100%;" : double.IsNaN(canvas.Width) ? "width:0;" : string.Empty)
        + (filled.Height ? (parent != ParentKind.Single ? "height:100%;" : string.Empty) : double.IsNaN(canvas.Height) ? "height:0;" : string.Empty);

    /// <summary>
    /// The area the canvas and its children paint, in the canvas's pixels: its own area where it has a size of its own (the
    /// page's layout sizes a canvas that fills its cell) and the bounds of what each child draws, its geometry widened by its
    /// pen for a shape, turned by its render transform; nothing when none has an area.
    /// </summary>
    private static Rect? Drawn(Size size, IEnumerable<Control> children)
    {
        Rect? area = size.Width > 0 && size.Height > 0 ? new Rect(size) : null;
        foreach (var extent in children.Select(Extent).Where(extent => extent.Width > 0 && extent.Height > 0))
        {
            area = area?.Union(extent) ?? extent;
        }

        return area;
    }

    private static Rect Extent(Control child)
    {
        var bounds = child.Bounds;
        var drawn = child is Shape { RenderedGeometry: { } geometry } shape
            ? shape.Stroke is null ? geometry.Bounds : geometry.GetRenderBounds(new Pen(shape.Stroke, shape.StrokeThickness, null, shape.StrokeLineCap, shape.StrokeJoin, shape.StrokeMiterLimit))
            : new Rect(bounds.Size);
        if (child.RenderTransform is { } transform && !transform.Value.IsIdentity)
        {
            var origin = child.RenderTransformOrigin.ToPixels(bounds.Size);
            var offset = Matrix.CreateTranslation(origin.X, origin.Y);
            drawn = drawn.TransformToAABB(-offset * transform.Value * offset);
        }

        return drawn.Translate(bounds.Position);
    }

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
