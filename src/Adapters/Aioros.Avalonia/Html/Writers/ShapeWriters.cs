using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Vectors;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Diagnostics;
using Avalonia.Layout;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace Aioros.Avalonia.Html.Writers;

internal static class ShapeWriters
{
    private static readonly AvaloniaProperty[] Geometric =
    [
        Path.DataProperty, Polyline.PointsProperty, Polygon.PointsProperty, Line.StartPointProperty, Line.EndPointProperty,
        Shape.FillProperty, Shape.StrokeProperty, Shape.StrokeThicknessProperty, Arc.StartAngleProperty, Arc.SweepAngleProperty,
        Sector.StartAngleProperty, Sector.SweepAngleProperty, PathIcon.DataProperty,
    ];

    public static void WriteGeometry(HtmlContext context, Shape shape, ParentKind parent)
    {
        if (BoundGeometry.Writes(context, shape, parent))
        {
            return;
        }

        var paints = new SvgPaints { Follows = true };
        FailWhenBound(context, shape, paints: paints);
        var laidOut = shape is Arc or Sector or Rectangle or Ellipse ? LayOut(shape) : (Rect?)null;
        if (ShapeElements.Of(shape is Path path ? path.Data : shape.DefiningGeometry, shape.Fill is not null) is not { } element)
        {
            return;
        }

        var bounds = element.Bounds;
        var stretched = shape.Stretch != Stretch.None && laidOut is null;
        var view = laidOut ?? (stretched ? bounds : new Rect(0, 0, Math.Max(bounds.Right, 0), Math.Max(bounds.Bottom, 0)));
        var width = double.IsNaN(shape.Width) ? view.Width : shape.Width;
        var height = double.IsNaN(shape.Height) ? view.Height : shape.Height;
        var style = context.Box(shape, parent, size: false);
        style.Append("flex-shrink:0;");
        style.Append(stretched ? Across(shape) : string.Empty);
        var preserve = Preserve(stretched ? shape.Stretch : Stretch.None);
        var (target, toUser) = stretched ? Rendered(shape, bounds) : (bounds, Matrix.Identity);
        context.Plan.Literal($"<svg width=\"{CssValues.Num(width)}\" height=\"{CssValues.Num(height)}\" viewBox=\"{ViewBox(stretched ? Flat(view) : view)}\"{preserve} overflow=\"visible\"");
        Classed(context, shape, style);
        paints.Write(context.Plan, ShapePaint.Markup(shape, element, paints, string.Empty, target, toUser, nonScaling: stretched));
        paints.Write(context.Plan);
        context.Plan.Literal("</svg>");
    }

    /// <summary>The class of a shape drawn as SVG, hit on its painted geometry alone as Avalonia hits a shape (<see cref="Panels.EmptyBoxes"/>), and its place in a canvas that the model binds as its inline style (<see cref="Panels.CanvasPlacement.Slots"/>), closing its opening tag.</summary>
    public static void Classed(HtmlContext context, Shape shape, StringBuilder style)
    {
        var placed = Panels.CanvasPlacement.Slots(shape).ToList();
        context.Plan.Literal($" class=\"{context.Classes(shape, Panels.EmptyBoxes.Class(context.Sheet), BoundStyles.Strip(style, placed))}\"");
        context.Placed(shape, placed);
        context.Plan.Literal(">");
    }

    /// <summary>The SVG aspect ratio that stretches a shape's view box as its <c>Stretch</c> stretches its geometry.</summary>
    public static string Preserve(Stretch stretch) => stretch switch
    {
        Stretch.Fill => " preserveAspectRatio=\"none\"",
        Stretch.Uniform => " preserveAspectRatio=\"xMinYMin meet\"",
        Stretch.UniformToFill => " preserveAspectRatio=\"xMinYMin slice\"",
        _ => string.Empty,
    };

    public static void WriteBox(HtmlContext context, Shape shape, ParentKind parent)
    {
        if ((SvgPaints.IsGradient(shape.Fill) || SvgPaints.IsGradient(shape.Stroke) || shape.StrokeDashArray is { Count: > 0 } || shape.Fill is IImageBrush { Opacity: < 1 } || shape.Stroke is IImageBrush)
            && !double.IsNaN(shape.Width) && !double.IsNaN(shape.Height))
        {
            WriteGeometry(context, shape, parent);
            return;
        }

        FailWhenBound(context, shape, fillFollows: FillsBox(shape));
        var style = context.Box(shape, parent);
        style.Append("flex-shrink:0;");
        var stroked = BoxPaint(style, shape);
        if (shape is Ellipse)
        {
            style.Append("border-radius:50%;");
        }
        else if (shape is Rectangle rectangle && (rectangle.RadiusX > 0 || rectangle.RadiusY > 0))
        {
            var half = stroked ? shape.StrokeThickness / 2 : 0;
            var (x, y) = (CssValues.Px(rectangle.RadiusX + half), CssValues.Px(rectangle.RadiusY + half));
            style.Append(x == y ? $"border-radius:{x};" : $"border-radius:{x}/{y};");
        }

        context.Plan.Literal("<div");
        context.Root(shape, null, style);
        context.Plan.Literal("></div>");
    }

    /// <summary>
    /// A box shape's fill as its background and its stroke as its border; a gradient stroke is the transparent border
    /// showing a gradient layer under the fill, or without a fill a border image, or a gradient masked to the border band
    /// for a rounded shape, whose corners a border image would square. Whether it has a stroke.
    /// </summary>
    private static bool BoxPaint(StringBuilder style, Shape shape)
    {
        var size = BoxStyles.Sized(shape);
        var fill = CssValues.Paint(shape.Fill, size);
        var gradient = shape.StrokeThickness > 0 && CssValues.Brush(shape.Stroke) is null ? CssGradients.Of(shape.Stroke, size) : null;
        var ring = gradient is not null && fill is null && Rounded(shape);
        style.Append((BoxStyles.Layered(fill, gradient) ?? fill ?? (ring ? $"{gradient} border-box" : null)) is { } background ? $"background:{background};" : string.Empty);
        if ((shape.StrokeThickness > 0 ? CssValues.Brush(shape.Stroke) ?? (gradient is null ? null : "transparent") : null) is not { } stroke)
        {
            return false;
        }

        style.Append(CultureInfo.InvariantCulture, $"border:{CssValues.Px(shape.StrokeThickness)} {LineStyle(shape)} {stroke};");
        style.Append(Unfilled(gradient, fill, ring));
        return true;
    }

    private static string Unfilled(string? gradient, string? fill, bool ring) =>
        ring ? BoxStyles.RingMask : gradient is not null && fill is null ? $"border-image:{gradient} 1;" : string.Empty;

    private static bool Rounded(Shape shape) => shape is Ellipse || shape is Rectangle { RadiusX: > 0 } || shape is Rectangle { RadiusY: > 0 };

    /// <summary>
    /// The CSS line style of a box's stroke: solid without dashes, dotted for dashes no longer than
    /// the stroke is thick, dashed otherwise; a sized box is drawn as SVG instead, with Avalonia's exact dashes.
    /// </summary>
    private static string LineStyle(Shape shape) => shape.StrokeDashArray switch
    {
        null or { Count: 0 } => "solid",
        [<= 1, ..] => "dotted",
        _ => "dashed",
    };

    public static void WritePathIcon(HtmlContext context, PathIcon icon, ParentKind parent)
    {
        FailWhenBound(context, icon);
        if (icon.Data is not { } geometry || SkiaGeometry.Path(geometry) is not { } data)
        {
            return;
        }

        var style = context.Box(icon, parent, size: false);
        style.Append("flex-shrink:0;");
        var local = icon.GetDiagnostic(PathIcon.ForegroundProperty).Priority < BindingPriority.Inherited;
        style.Append(local && CssValues.Brush(icon.Foreground) is { } color ? $"color:{color};" : string.Empty);
        var width = double.IsNaN(icon.Width) ? geometry.Bounds.Width : icon.Width;
        var height = double.IsNaN(icon.Height) ? geometry.Bounds.Height : icon.Height;
        context.Plan.Literal($"<svg width=\"{CssValues.Num(width)}\" height=\"{CssValues.Num(height)}\" viewBox=\"{ViewBox(geometry.Bounds)}\" fill=\"currentColor\" class=\"{context.Classes(icon, null, style)}\">");
        context.Plan.Literal($"<path d=\"{data.Data}\"{(data.EvenOdd ? " fill-rule=\"evenodd\"" : string.Empty)}/></svg>");
    }

    /// <summary>
    /// Fails the plan on a geometric property bound to the model, which the shape's markup holds as a constant;
    /// <paramref name="pointsFollow"/> lets bound points through, written as a slot, <paramref name="fillFollows"/> a box
    /// shape's fill (<see cref="FillsBox"/>), and <paramref name="paints"/> the solid fill and stroke they write as slots
    /// (<see cref="SvgPaints.Followed"/>); a bound fill or stroke they do not follow names its gradient.
    /// </summary>
    public static void FailWhenBound(HtmlContext context, Control control, bool pointsFollow = false, bool fillFollows = false, SvgPaints? paints = null)
    {
        bool Follows(AvaloniaProperty property) =>
            (pointsFollow && (property == Polyline.PointsProperty || property == Polygon.PointsProperty || property == Path.DataProperty))
            || (fillFollows && property == Shape.FillProperty)
            || (paints is not null && control is Shape shape && (property == Shape.FillProperty || property == Shape.StrokeProperty) && paints.Followed(shape, property));
        if (context.Plan.Planning && Geometric.FirstOrDefault(property => !Follows(property) && context.Plan.ReadsModel(control, property)) is { } bound)
        {
            context.Plan.Fail((bound == Shape.FillProperty || bound == Shape.StrokeProperty) && control.GetValue(bound) is IBrush and not ISolidColorBrush
                ? $"{control.GetType().Name}.{bound.Name} is bound to a brush that is not a solid color, whose SVG paint depends on the shape's geometry"
                : $"{control.GetType().Name}.{bound.Name} is bound");
        }
    }

    /// <summary>Whether a box shape's fill is its element's whole background, so a bound fill is written in its inline style as a bound background is; a gradient stroke shares the background with the fill.</summary>
    public static bool FillsBox(Shape shape) => shape is Ellipse or Rectangle && !(shape.StrokeThickness > 0 && SvgPaints.IsGradient(shape.Stroke));

    private static Rect LayOut(Shape shape)
    {
        var size = new Size(double.IsNaN(shape.Width) ? 100 : shape.Width, double.IsNaN(shape.Height) ? 100 : shape.Height);
        shape.Measure(size);
        shape.Arrange(new Rect(size));
        return new Rect(size);
    }

    /// <summary>
    /// The rendered bounds of a stretched shape and the matrix from its rendered geometry back to its own, so its paints
    /// are placed on the rendered geometry as Avalonia places them while the view box does the stretch.
    /// </summary>
    private static (Rect Target, Matrix ToUser) Rendered(Shape shape, Rect bounds)
    {
        var size = BoxStyles.Sized(shape);
        if (size.Width <= 0 || size.Height <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
        {
            return (bounds, Matrix.Identity);
        }

        var (scaleX, scaleY) = (size.Width / bounds.Width, size.Height / bounds.Height);
        (scaleX, scaleY) = shape.Stretch switch
        {
            Stretch.Uniform => (Math.Min(scaleX, scaleY), Math.Min(scaleX, scaleY)),
            Stretch.UniformToFill => (Math.Max(scaleX, scaleY), Math.Max(scaleX, scaleY)),
            _ => (scaleX, scaleY),
        };
        return (new Rect(0, 0, bounds.Width * scaleX, bounds.Height * scaleY), new Matrix(1 / scaleX, 0, 0, 1 / scaleY, bounds.X, bounds.Y));
    }

    /// <summary>
    /// The size of a stretched shape as wide as its slot, as Avalonia's <c>Shape.CalculateSizeAndTransform</c> sizes it:
    /// <c>Fill</c> stretches each axis on its own, so its height is its <c>Height</c> or, with no height to fill, the
    /// geometry's (the element's <c>height</c> attribute), and only a uniform stretch takes its height from its width
    /// (MEDIA-46).
    /// </summary>
    public static string Across(Shape shape) =>
        !double.IsNaN(shape.Width) || shape.HorizontalAlignment != HorizontalAlignment.Stretch ? string.Empty
        : shape.Stretch == Stretch.Fill || !double.IsNaN(shape.Height) ? "width:100%;" : "width:100%;height:auto;";

    /// <summary>A stretched view box with no extent on an axis (a flat series) given one, so it draws as Avalonia scales it to nothing at the box's edge instead of disabling the SVG.</summary>
    private static Rect Flat(Rect view) => new(view.X, view.Y, view.Width > 0 ? view.Width : 1, view.Height > 0 ? view.Height : 1);

    private static string ViewBox(Rect rect) =>
        $"{CssValues.Num(rect.X)} {CssValues.Num(rect.Y)} {CssValues.Num(rect.Width)} {CssValues.Num(rect.Height)}";
}
