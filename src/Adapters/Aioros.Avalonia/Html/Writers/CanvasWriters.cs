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
/// A <see cref="Canvas"/> of shapes as a drawing: a box at the size Avalonia arranges it at, none on a side it gives no
/// size, holding one <c>&lt;svg&gt;</c> over what its shapes draw, the canvas's own area and every shape's painted bounds
/// (outside the canvas too, as Avalonia draws them; only the canvas's own area when the canvas has a size and the model
/// gives a shape's geometry, what it paints outside shown by the drawing's visible overflow), whose view box starts where that area does so user units are the
/// canvas's CSS pixels as in Avalonia: each shape is the element of its rendered geometry (its stretch and its size
/// applied), placed where the canvas arranges it (<c>Canvas.Left</c>/<c>Top</c>, else <c>Right</c>/<c>Bottom</c>, else 0),
/// in <c>ZIndex</c> order, with its opacity and render transform. A canvas holding controls, or shapes placed by a binding,
/// places boxes instead (<see cref="Panels.CanvasPlacement"/>); a canvas in a control template, whose code places its
/// other children at run time (Ursa's <c>Marquee</c> moves its content on a timer), draws its shapes alone.
/// </summary>
internal static class CanvasWriters
{
    public static void WriteCanvas(HtmlContext context, Canvas canvas, ParentKind parent)
    {
        var filled = Filled(canvas, parent);
        var hidden = canvas.Children.OfType<Shape>().Where(static child => !child.IsVisible && LocalBindings.IsBound(child, Visual.IsVisibleProperty)).ToHashSet();
        var shown = hidden.Select(static child => LocalBindings.Override(child, Visual.IsVisibleProperty, true)).ToList();
        try
        {
            Write(context, canvas, parent, filled, hidden);
        }
        finally
        {
            shown.ForEach(static lease => lease?.Dispose());
            _ = hidden.Count > 0 ? LayOut(canvas, filled) : default;
        }
    }

    /// <summary>
    /// Writes the canvas with the shapes a bound visibility hides in this model laid out as shown, so its drawing's area is
    /// the same for every model: a plan writes each shape whose visibility is bound inside a condition, and the page's own
    /// render leaves out the hidden ones (<paramref name="hidden"/>).
    /// </summary>
    private static void Write(HtmlContext context, Canvas canvas, ParentKind parent, (bool Width, bool Height) filled, HashSet<Shape> hidden)
    {
        if (canvas.Children.OfType<Shape>().Any(shape => FromLayout(context, shape)) && TopLevel.GetTopLevel(canvas) is Window window)
        {
            Hosting.Realization.Measure(window);
        }

        var size = LayOut(canvas, filled);
        var children = canvas.Children.OfType<Shape>().Where(child => child.IsVisible).OrderBy(child => child.ZIndex).ToList();
        var given = children.Any(child => Vectors.BoundGeometry.Property(context, child) is not null);
        var background = CssValues.Paint(canvas.Background, size);
        var style = context.Box(canvas, parent);
        style.Append("display:flow-root;contain:size;");
        style.Append(background is not null ? $"background:{background};" : "pointer-events:none;");
        style.Append(Sized(canvas, parent, filled));
        context.Plan.Literal("<div");
        context.Root(canvas, null, style);
        context.Plan.Literal(">");
        if (children.Count > 0 && (given && size.Width > 0 && size.Height > 0 ? new Rect(size) : Drawn(size, children)) is { } area)
        {
            WriteDrawing(context, children, area, hidden);
        }

        context.Plan.Literal("</div>");
    }

    /// <summary>
    /// The drawing: an <c>&lt;svg&gt;</c> over the area, in the canvas's flow so the page paints it in its order as Avalonia
    /// does (a positioned one would paint over the siblings after the canvas), its margins placing it where the area starts
    /// in a box whose size is the canvas's alone (<c>contain:size</c>, as an unsized canvas measures nothing). It lets the
    /// pointer through to the canvas's box, or past a canvas without a background, and its shapes take it back on what they
    /// paint, as Avalonia hit-tests a canvas on its own bounds when it has a background and each shape on its geometry, where
    /// an <c>&lt;svg&gt;</c> in HTML is hit on its whole box (<see cref="Panels.EmptyBoxes"/>). A shape a bound visibility
    /// hides is left out with its definitions kept, as the plan, which writes it inside a condition, defines its paints
    /// for every model (MEDIA-285).
    /// </summary>
    private static void WriteDrawing(HtmlContext context, List<Shape> children, Rect area, HashSet<Shape> hidden)
    {
        var placed = new StringBuilder(area.Position == default ? "display:block;overflow:visible;" : $"display:block;margin:{CssValues.Px(area.Y)} 0 0 {CssValues.Px(area.X)};overflow:visible;");
        var view = area.Position == default ? string.Empty : $" viewBox=\"{CssValues.Num(area.X)} {CssValues.Num(area.Y)} {CssValues.Num(area.Width)} {CssValues.Num(area.Height)}\"";
        context.Plan.Literal($"<svg width=\"{CssValues.Num(area.Width)}\" height=\"{CssValues.Num(area.Height)}\"{view} class=\"{context.Sheet.Class(Panels.EmptyBoxes.Class(context.Sheet), placed)}\">");
        var paints = new SvgPaints { Follows = true };
        foreach (var shape in children)
        {
            if (context.Plan.Planning && context.Plan.BoundFlag(shape, Visual.IsVisibleProperty) is { } visible)
            {
                context.Plan.Begin(context.Plan.Scope);
                context.Plan.Mark = context.Plan.Design ? DesignMarks.Of(shape) : null;
                WriteShape(context, shape, paints, area);
                context.Plan.Add(new ConditionNode(visible.Getter, context.Plan.End()) { Source = visible.Spec });
            }
            else if (hidden.Contains(shape))
            {
                context.Plan.Begin(context.Plan.Scope);
                WriteShape(context, shape, paints, area);
                _ = context.Plan.End();
            }
            else
            {
                context.Plan.Mark = context.Plan.Design ? DesignMarks.Of(shape) : null;
                WriteShape(context, shape, paints, area);
            }
        }

        context.Plan.Mark = null;
        paints.Write(context.Plan);
        context.Plan.Literal("</svg>");
    }

    /// <summary>
    /// Whether the shape is an unstretched path whose data the model gives, read without a converter, and whose paint does
    /// not depend on its bounds (Trailhead's route), written as the slots of each geometry (<see cref="Vectors.BoundGeometry"/>) at the place the
    /// canvas arranges it.
    /// </summary>
    private static bool Traced(HtmlContext context, Shape shape) =>
        shape is global::Avalonia.Controls.Shapes.Path { Stretch: Stretch.None } && Vectors.BoundGeometry.Property(context, shape) is not null && Vectors.BoundGeometry.Paintable(shape)
        && LocalBindings.Of(shape, global::Avalonia.Controls.Shapes.Path.DataProperty) is { } binding && BindingFormats.Converter(binding) is null;

    /// <summary>
    /// Whether a shape's points or data come from a binding that does not read the model, the bounds of other controls
    /// through a converter (Kinship's connectors, a <c>MultiBinding</c> of two cards' <c>#Name.Bounds</c>), which exist only
    /// once the page is laid out, where the engine lays nothing out for a page the browser lays out.
    /// </summary>
    private static bool FromLayout(HtmlContext context, Shape shape) =>
        (shape switch { Polyline => (AvaloniaProperty)Polyline.PointsProperty, Polygon => Polygon.PointsProperty, global::Avalonia.Controls.Shapes.Path => global::Avalonia.Controls.Shapes.Path.DataProperty, _ => null }) is { } property
        && LocalBindings.HasBinding(shape, property) && !context.Plan.ReadsModel(shape, property);

    /// <summary>
    /// The sides an unsized canvas fills: its width when it stretches across its parent, its height when it stretches in a
    /// cell whose height the parent sets (a grid's, a panel's, a dock's) or as a decorator's only child, where Avalonia
    /// arranges it at the cell's size; none in a canvas, which measures its children with no bounds.
    /// </summary>
    private static (bool Width, bool Height) Filled(Canvas canvas, ParentKind parent) =>
        (double.IsNaN(canvas.Width) && canvas.HorizontalAlignment == HorizontalAlignment.Stretch && parent != ParentKind.Canvas,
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
    private static Rect? Drawn(Size size, IEnumerable<Shape> children)
    {
        Rect? area = size.Width > 0 && size.Height > 0 ? new Rect(size) : null;
        foreach (var extent in children.Select(Extent).Where(extent => extent.Width > 0 && extent.Height > 0))
        {
            area = area?.Union(extent) ?? extent;
        }

        return area;
    }

    private static Rect Extent(Shape child)
    {
        var bounds = child.Bounds;
        var drawn = child.RenderedGeometry is not { } geometry ? new Rect(bounds.Size)
            : child.Stroke is null ? geometry.Bounds
            : geometry.GetRenderBounds(new Pen(child.Stroke, child.StrokeThickness, null, child.StrokeLineCap, child.StrokeJoin, child.StrokeMiterLimit));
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

    private static void WriteShape(HtmlContext context, Shape shape, SvgPaints paints, Rect area)
    {
        var pointed = shape is Polyline or Polygon && shape.Stretch == Stretch.None;
        var traced = Traced(context, shape);
        var given = pointed && Vectors.BoundGeometry.Property(context, shape) is not null;
        if (context.Plan.Planning && given && !Vectors.BoundGeometry.Paintable(shape))
        {
            context.Plan.Fail($"{shape.GetType().Name}.Points is bound, and its paint depends on the shape's geometry: {BoxedGradients.Unboxed}");
        }

        ShapeWriters.FailWhenBound(context, shape, pointsFollow: pointed || traced, paints: paints);
        var motion = new StringBuilder();
        var animated = MotionStyles.Append(shape, motion, context.Sheet);
        var moving = motion.Length > 0;
        var filter = paints.Filter(shape.Effect, Local(shape, area)) is { } effect ? $" filter=\"{effect}\"" : string.Empty;
        filter += paints.Mask(shape.OpacityMask, new Rect(shape.Bounds.Size)) is { } mask ? $" mask=\"{mask}\"" : string.Empty;
        var placement = (moving ? Moving(context, shape, motion, animated) : Placement(shape)) + filter;
        context.Plan.Literal(moving ? $"<g{Position(shape.Bounds)}>" : string.Empty);
        WriteElement(context, shape, paints, placement, (pointed, traced, given));
        context.Plan.Literal(moving ? "</g>" : string.Empty);
    }

    /// <summary>The shape's element: its points or its path data as slots when the model gives them, its rendered geometry otherwise.</summary>
    private static void WriteElement(HtmlContext context, Shape shape, SvgPaints paints, string placement, (bool Pointed, bool Traced, bool Given) drawn)
    {
        var (pointed, traced, given) = drawn;
        if (pointed)
        {
            var (tag, points, rule) = shape is Polyline polyline ? ("polyline", Polyline.PointsProperty, polyline.FillRule) : ("polygon", Polygon.PointsProperty, ((Polygon)shape).FillRule);
            context.Plan.Literal($"<{tag}{placement} points=\"");
            context.Plan.Value(shape, points, ValueFormat.Points);
            context.Plan.Literal("\"");
            paints.Write(context.Plan, ShapePaint.Attributes(shape, paints, given ? default : shape.DefiningGeometry?.Bounds ?? default, Matrix.Identity, rule == FillRule.EvenOdd) + "/>" + paints.Beside());
        }
        else if (traced)
        {
            var argument = $"path|0|NaN|NaN|{(shape.Fill is null ? 0 : 1)}";
            context.Plan.Literal($"<path{placement} d=\"");
            context.Plan.ModelValue(shape, global::Avalonia.Controls.Shapes.Path.DataProperty, ValueFormat.ShapeData, argument);
            context.Plan.Literal("\"");
            paints.Write(context.Plan, ShapePaint.Attributes(shape, paints, default, Matrix.Identity, evenOdd: false));
            context.Plan.Literal(" fill-rule=\"");
            context.Plan.ModelValue(shape, global::Avalonia.Controls.Shapes.Path.DataProperty, ValueFormat.ShapeRule, argument);
            paints.Write(context.Plan, "\"/>" + paints.Beside());
        }
        else if (ShapeElements.Of(shape.RenderedGeometry, shape.Fill is not null) is { } element)
        {
            paints.Write(context.Plan, ShapePaint.Markup(shape, element, paints, placement, element.Bounds, Matrix.Identity));
        }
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

    /// <summary>The drawing's area in the shape's own space, which its placement moves into the drawing's, where a filter's region is given.</summary>
    private static Rect Local(Shape shape, Rect area)
    {
        var bounds = shape.Bounds;
        var origin = shape.RenderTransformOrigin.ToPixels(bounds.Size);
        var offset = Matrix.CreateTranslation(origin.X, origin.Y);
        var placed = shape.RenderTransform is { Value.IsIdentity: false } transform ? -offset * transform.Value * offset * Matrix.CreateTranslation(bounds.X, bounds.Y) : Matrix.CreateTranslation(bounds.X, bounds.Y);
        return placed.TryInvert(out var back) ? area.TransformToAABB(back) : area;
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
