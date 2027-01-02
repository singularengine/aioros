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
        if (BoundGeometry.Writes(context, shape, parent) || BoundEllipses.Writes(context, shape, parent) || BoundFigures.Writes(context, shape, parent))
        {
            return;
        }

        var paints = new SvgPaints { Follows = true };
        var angle = BoundArcs.Angle(context.Plan, shape);
        FailWhenBound(context, shape, anglesFollow: angle is not null, paints: paints);
        FailWhenPlaced(context, shape);
        var laidOut = shape is Arc or Sector or Rectangle or Ellipse ? LayOut(shape) : (Rect?)null;
        if (ShapeElements.Of(shape is Path path ? path.Data : shape.DefiningGeometry, shape.Fill is not null) is not { } element)
        {
            return;
        }

        var bounds = element.Bounds;
        var stretched = shape.Stretch != Stretch.None && laidOut is null;
        var (view, width, height) = Viewed(shape, bounds, laidOut, stretched);
        var style = context.Box(shape, parent, size: false);
        style.Append("flex-shrink:0;");
        style.Append(stretched ? Across(shape) : Unscaled(style));
        style.Append(Arranged(shape, parent, stretched || laidOut is not null));
        if (!stretched && laidOut is null && shape.StrokeThickness > 0)
        {
            (view, width, height) = Thin(style, view, width, height);
        }

        var preserve = Preserve(stretched ? shape.Stretch : Stretch.None);
        var (target, toUser) = stretched ? Rendered(shape, bounds) : (bounds, Matrix.Identity);
        context.Plan.Literal($"<svg width=\"{CssValues.Num(width)}\" height=\"{CssValues.Num(height)}\"{Viewing(view, stretched, laidOut is not null)}{preserve} overflow=\"visible\"");
        Classed(context, shape, style);
        var full = ShapePaint.Markup(shape, element, paints, string.Empty, target, toUser, nonScaling: stretched);
        var markup = BoundArcs.Slotted(context.Plan, shape, angle, element, full, view.Size, paints);
        paints.Write(context.Plan, markup);
        if (!BoundArcs.WritesDefinitions(context.Plan, shape, angle, paints, view.Size, full[(element.Tag.Length + element.Attributes.Length + 1)..]))
        {
            paints.Write(context.Plan);
        }
        context.Plan.Literal("</svg>");
    }

    /// <summary>
    /// An unstretched stroked shape with no width or no height, a horizontal or vertical line, which Avalonia measures 0
    /// on that side and strokes past its box (<c>Shape.CalculateSizeAndTransform</c> gives the geometry's right and bottom,
    /// <c>Shape.Render</c> draws the pen unclipped), drawn 1 pixel wide on that side, a negative margin taking the pixel
    /// back from the layout: SVG renders nothing in a viewport or a view box of zero width or height.
    /// </summary>
    private static (Rect View, double Width, double Height) Thin(StringBuilder style, Rect view, double width, double height)
    {
        var margined = style.ToString().Contains("margin", StringComparison.Ordinal);
        style.Append(width > 0 || margined ? string.Empty : "margin-right:-1px;");
        style.Append(height > 0 || margined ? string.Empty : "margin-bottom:-1px;");
        var (thinWidth, thinHeight) = (width > 0 ? width : 1, height > 0 ? height : 1);
        return (new Rect(view.X, view.Y, view.Width > 0 ? view.Width : 1, view.Height > 0 ? view.Height : 1), thinWidth, thinHeight);
    }

    /// <summary>
    /// The view box of a shape's SVG and its size: a laid out box shape's own box, a stretched shape's geometry bounds,
    /// and an unstretched shape's box from the origin at its own width and height, or at the geometry's right and bottom
    /// without them, where Avalonia draws its geometry at its own coordinates (<c>Shape.CalculateSizeAndTransform</c>).
    /// </summary>
    private static (Rect View, double Width, double Height) Viewed(Shape shape, Rect bounds, Rect? laidOut, bool stretched)
    {
        var view = laidOut ?? (stretched ? bounds : new Rect(0, 0, Math.Max(bounds.Right, 0), Math.Max(bounds.Bottom, 0)));
        var width = double.IsNaN(shape.Width) ? view.Width : shape.Width;
        var height = double.IsNaN(shape.Height) ? view.Height : shape.Height;
        return (stretched || laidOut is not null ? view : new Rect(0, 0, width, height), width, height);
    }

    /// <summary>The view box of a stretched or laid out shape; an unstretched one has none (<see cref="Unscaled"/>).</summary>
    private static string Viewing(Rect view, bool stretched, bool laidOut) =>
        stretched || laidOut ? $" viewBox=\"{ViewBox(stretched ? Flat(view) : view)}\"" : string.Empty;

    /// <summary>
    /// An unstretched shape's drawing kept at its own scale: Avalonia draws a shape with <c>Stretch="None"</c> at its
    /// geometry's coordinates whatever slot it is arranged in (<c>Shape.CalculateSizeAndTransform</c> leaves its transform
    /// the identity), so its SVG has no view box, whose user units are then the box's pixels from its top left corner
    /// whatever size its limits or the model give the box (SVG 2 §8.2), and it does not grow and keeps its own size as its basis: a basis of 0% that does not grow lays it out 0 px tall in a column.
    /// </summary>
    public static string Unscaled(StringBuilder style) => style.ToString().Contains(BoxStyles.Fills, StringComparison.Ordinal) ? "flex:0 0 auto;" : string.Empty;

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
        if (DrawnAsSvg(shape))
        {
            WriteSvgBox(context, shape, parent);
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

    private static void WriteSvgBox(HtmlContext context, Shape shape, ParentKind parent)
    {
        if (RoundedShapes.Follows(shape))
        {
            RoundedShapes.Write(context, (Rectangle)shape, parent);
            return;
        }

        if (Resized(shape))
        {
            WriteResized(context, shape, parent);
            return;
        }

        if (RoundedShapes.Unfollowed(shape) is { } unfollowed)
        {
            context.Plan.Warn(unfollowed);
        }

        WriteGeometry(context, shape, parent);
    }

    /// <summary>Whether a sized box shape is drawn as SVG, for a paint or dashes its element's background and border cannot draw.</summary>
    private static bool DrawnAsSvg(Shape shape) =>
        (SvgPaints.IsGradient(shape.Fill) || SvgPaints.IsGradient(shape.Stroke) || shape.StrokeDashArray is { Count: > 0 } || shape.Fill is IImageBrush { Opacity: < 1 } || shape.Stroke is IImageBrush)
        && (!double.IsNaN(shape.Width) && !double.IsNaN(shape.Height) || shape is Ellipse { StrokeDashArray.Count: > 0 } && Sized(shape) is { Width: > 0, Height: > 0 });

    /// <summary>Whether an ellipse or a square rectangle drawn as SVG, its stroke solid and undashed, has a width or a height the model gives (ENGINE-961).</summary>
    public static bool Resized(Shape shape) =>
        shape is Ellipse or Rectangle { RadiusX: 0, RadiusY: 0 }
        && ((!SvgPaints.IsGradient(shape.Stroke) && shape.StrokeDashArray is not { Count: > 0 } && (LocalBindings.IsBound(shape, Layoutable.WidthProperty) || LocalBindings.IsBound(shape, Layoutable.HeightProperty)))
            || Styled(shape, Layoutable.WidthProperty) || Styled(shape, Layoutable.HeightProperty));

    /// <summary>Whether a shape's width or height comes from a style (MEDIA-280, MEDIA-284).</summary>
    public static bool Styled(Shape shape) => Styled(shape, Layoutable.WidthProperty) || Styled(shape, Layoutable.HeightProperty);

    /// <summary>Whether a shape's size comes from a style, which a container query or a state may change on the web where the drawing must follow it (MEDIA-280).</summary>
    private static bool Styled(Shape shape, AvaloniaProperty property) =>
        shape.GetDiagnostic(property).Priority is BindingPriority.Style or BindingPriority.StyleTrigger;

    /// <summary>
    /// A box shape drawn as SVG whose size the model gives (Crux's holds, sized from the model with a radial gradient): its
    /// box an element whose bound width and height are slots, the drawing at a constant 100 by 100 stretched over it as Avalonia stretches the
    /// geometry and its gradient's relative points over the shape's bounds, so every item is drawn at its own size
    /// (ENGINE-961); a stroke is drawn inside the bounds, as Avalonia insets the geometry by half its thickness: the box is
    /// padded by that half and the stroke does not scale with the drawing.
    /// </summary>
    private static void WriteResized(HtmlContext context, Shape shape, ParentKind parent)
    {
        var paints = new SvgPaints { Follows = true };
        FailWhenBound(context, shape, paints: paints);
        var unit = new Rect(0, 0, 100, 100);
        if (ShapeElements.Of(shape is Ellipse ? new EllipseGeometry(unit) : new RectangleGeometry(unit), shape.Fill is not null) is not { } element)
        {
            return;
        }

        var style = context.Box(shape, parent);
        var stroked = shape.Stroke is not null && shape.StrokeThickness > 0;
        style.Append("flex-shrink:0;");
        style.Append(stroked ? $"padding:{CssValues.Px(shape.StrokeThickness / 2)};" : string.Empty);
        context.Plan.Literal("<div");
        context.Root(shape, null, style);
        context.Plan.Literal($"><svg width=\"100%\" height=\"100%\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"none\"{(stroked ? " overflow=\"visible\"" : string.Empty)} class=\"{context.Sheet.Class(null, new StringBuilder("display:block;"))}\">");
        paints.Write(context.Plan, ShapePaint.Markup(shape, element, paints, string.Empty, element.Bounds, Matrix.Identity, nonScaling: stroked));
        paints.Write(context.Plan);
        context.Plan.Literal("</svg></div>");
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
        if (SeeThroughEdges.SeeThrough(shape.Stroke, shape.StrokeThickness, shape.StrokeDashArray is { Count: > 0 }, shape is Ellipse ? CssValues.Brush(shape.Fill) : null) is { } inset)
        {
            style.Append(inset);
            return true;
        }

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
        var local = Looks.InheritedValues.Own(icon, PathIcon.ForegroundProperty);
        style.Append(local && CssValues.Brush(icon.Foreground) is { } color ? $"color:{color};" : string.Empty);
        var width = double.IsNaN(icon.Width) ? geometry.Bounds.Width : icon.Width;
        var height = double.IsNaN(icon.Height) ? geometry.Bounds.Height : icon.Height;
        var size = $"width=\"{CssValues.Num(width)}\" height=\"{CssValues.Num(height)}\"";
        var path = $"<path d=\"{data.Data}\"{(data.EvenOdd ? " fill-rule=\"evenodd\"" : string.Empty)}/>";
        if (!Limited(context, icon))
        {
            context.Plan.Literal($"<svg {size} viewBox=\"{ViewBox(geometry.Bounds)}\" fill=\"currentColor\" class=\"{context.Classes(icon, null, style)}\">{path}</svg>");
            return;
        }

        context.Plan.Literal($"<svg {size} fill=\"currentColor\" class=\"{context.Classes(icon, null, style)}\">");
        context.Plan.Literal(string.Create(CultureInfo.InvariantCulture, $"<svg x=\"50%\" y=\"50%\" {size} viewBox=\"{ViewBox(geometry.Bounds)}\" overflow=\"visible\" style=\"transform:translate({CssValues.Px(-width / 2)},{CssValues.Px(-height / 2)})\">{path}</svg></svg>"));
    }

    /// <summary>
    /// Whether the icon's limits may lay its box out at another size than its drawing: Fluent's template draws the geometry
    /// in a <c>Viewbox</c> of the icon's own width and height, centered in the border its box is (<c>PathIcon.xaml</c>), so
    /// a minimum above that size or a maximum below it moves the box, not the drawing, which is then an SVG of its own at
    /// the middle of the box. Inside a container query, whose states must write the same markup but for the drawing's size
    /// (<see cref="Variants.QueryOutputs"/>), the icon stays one SVG.
    /// </summary>
    private static bool Limited(HtmlContext context, PathIcon icon) =>
        !context.Flags.Framed
        && (icon.MinWidth > 0 || icon.MinHeight > 0 || double.IsFinite(icon.MaxWidth) || double.IsFinite(icon.MaxHeight)
            || Limits.Any(property => LocalBindings.IsBound(icon, property)));

    private static readonly AvaloniaProperty[] Limits = [Layoutable.MinWidthProperty, Layoutable.MaxWidthProperty, Layoutable.MinHeightProperty, Layoutable.MaxHeightProperty];

    /// <summary>
    /// Fails the plan on a geometric property bound to the model, which the shape's markup holds as a constant;
    /// <paramref name="pointsFollow"/> lets bound points through, written as a slot, <paramref name="fillFollows"/> a box
    /// shape's fill (<see cref="FillsBox"/>), and <paramref name="paints"/> the solid fill and stroke they write as slots
    /// (<see cref="SvgPaints.Followed"/>); a bound fill or stroke they do not follow names its gradient.
    /// </summary>
    public static void FailWhenBound(HtmlContext context, Control control, bool pointsFollow = false, bool fillFollows = false, SvgPaints? paints = null, bool anglesFollow = false)
    {
        bool Follows(AvaloniaProperty property) =>
            Drawn(property, pointsFollow, anglesFollow)
            || (fillFollows && property == Shape.FillProperty)
            || (paints is not null && control is Shape shape && (property == Shape.FillProperty || property == Shape.StrokeProperty) && paints.Followed(shape, property));
        if (context.Plan.Planning && Geometric.FirstOrDefault(property => !Follows(property) && context.Plan.ReadsModel(control, property)) is { } bound)
        {
            context.Plan.Fail((bound == Shape.FillProperty || bound == Shape.StrokeProperty) && control.GetValue(bound) is IBrush and not ISolidColorBrush
                ? $"{control.GetType().Name}.{bound.Name} is bound to a brush whose SVG paint depends on the shape's geometry: {BoxedGradients.Unboxed}"
                : $"{control.GetType().Name}.{bound.Name} is bound");
        }
    }

    /// <summary>Fails the plan for a path whose geometry the model places in a way no slot follows (an ellipse's bound <c>Rect</c>), which the constant geometry would freeze at the compiled model's.</summary>
    private static void FailWhenPlaced(HtmlContext context, Shape shape)
    {
        if (context.Plan.Planning && shape is Path { Data: { } geometry }
            && Parts(geometry).SelectMany(static part => RegisteredProperties.Of(part.GetType()).Select(property => (part, property)))
                .FirstOrDefault(member => context.Plan.ReadsModel(member.part, member.property) && !context.Plan.IsFollowed(member.part, member.property)) is ({ } owner, { } placed))
        {
            context.Plan.Fail($"{FollowedBindings.Named(owner, placed)} is bound, and the plan does not follow it");
        }
    }

    /// <summary>A geometry and the figures and segments it is built of, each of which the model may bind.</summary>
    private static IEnumerable<AvaloniaObject> Parts(Geometry geometry) => geometry is PathGeometry { Figures: { } figures }
        ? [geometry, .. figures.SelectMany(static figure => (IEnumerable<AvaloniaObject>)[figure, .. figure.Segments ?? []])]
        : [geometry];

    private static bool Drawn(AvaloniaProperty property, bool pointsFollow, bool anglesFollow) =>
        (anglesFollow && (property == Arc.StartAngleProperty || property == Arc.SweepAngleProperty))
        || (pointsFollow && (property == Polyline.PointsProperty || property == Polygon.PointsProperty || property == Path.DataProperty));

    /// <summary>Whether a box shape's fill is its element's whole background, so a bound fill is written in its inline style as a bound background is; a gradient stroke shares the background with the fill.</summary>
    public static bool FillsBox(Shape shape) => shape is Ellipse or Rectangle && !(shape.StrokeThickness > 0 && SvgPaints.IsGradient(shape.Stroke));

    /// <summary>
    /// The size a box shape is drawn at: its own width and height, or on an axis without one the size Avalonia arranged it
    /// at, since its <c>DefiningGeometry</c> fills its bounds (an <c>Ellipse</c> in a 240 px cell is a 240 px ring);
    /// nothing on an axis it has neither.
    /// </summary>
    private static Size Sized(Shape shape)
    {
        if ((double.IsNaN(shape.Width) || double.IsNaN(shape.Height)) && shape.Bounds.Size == default && TopLevel.GetTopLevel(shape) is Window window)
        {
            Hosting.Realization.Measure(window);
        }

        return new(double.IsNaN(shape.Width) ? shape.Bounds.Width : shape.Width, double.IsNaN(shape.Height) ? shape.Bounds.Height : shape.Height);
    }

    private static Rect LayOut(Shape shape)
    {
        if ((double.IsNaN(shape.Width) || double.IsNaN(shape.Height)) && Sized(shape) is { Width: > 0, Height: > 0 } arranged)
        {
            return new Rect(arranged);
        }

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
    /// (MEDIA-46). The slot is the one inside the shape's margin, which <c>Layoutable.ArrangeCore</c> takes off before
    /// the shape is arranged (MEDIA-278).
    /// </summary>
    public static string Across(Shape shape) =>
        !double.IsNaN(shape.Width) || shape.HorizontalAlignment != HorizontalAlignment.Stretch ? string.Empty
        : shape.Stretch == Stretch.Fill || !double.IsNaN(shape.Height) ? $"width:{BoxStyles.Slot(shape)};" : $"width:{BoxStyles.Slot(shape)};height:auto;";

    /// <summary>
    /// The box of an unstretched shape on each axis it stretches on in a bounded slot: Avalonia arranges it at the slot inside
    /// its margin (<c>Layoutable.ArrangeCore</c>) while its geometry keeps its own coordinates, so its box is the slot's and
    /// its drawing stays at its corner, where an SVG keeps the size of its attributes.
    /// </summary>
    private static string Arranged(Shape shape, ParentKind parent, bool sized)
    {
        if (sized)
        {
            return string.Empty;
        }

        var across = shape.HorizontalAlignment == HorizontalAlignment.Stretch && double.IsNaN(shape.Width)
            && parent is ParentKind.Column or ParentKind.Single or ParentKind.Overlay or ParentKind.Dock or ParentKind.Grid or ParentKind.Uniform
            && !MeasureRoom.Unbounded(shape, horizontal: true);
        var down = shape.VerticalAlignment == VerticalAlignment.Stretch && double.IsNaN(shape.Height)
            && parent is ParentKind.Row or ParentKind.Single or ParentKind.Overlay or ParentKind.Dock or ParentKind.Grid or ParentKind.Uniform
            && !MeasureRoom.Unbounded(shape, horizontal: false);
        var sides = BoundStyles.Margin(shape) ? 0 : shape.Margin.Top + shape.Margin.Bottom;
        return (across ? $"width:{BoxStyles.Slot(shape)};" : string.Empty) + (down ? $"height:{(sides == 0 ? "100%" : $"calc(100% - {CssValues.Px(sides)})")};" : string.Empty);
    }

    /// <summary>A stretched view box with no extent on an axis (a flat series) given one, so it draws as Avalonia scales it to nothing at the box's edge instead of disabling the SVG.</summary>
    private static Rect Flat(Rect view) => new(view.X, view.Y, view.Width > 0 ? view.Width : 1, view.Height > 0 ? view.Height : 1);

    private static string ViewBox(Rect rect) =>
        $"{CssValues.Num(rect.X)} {CssValues.Num(rect.Y)} {CssValues.Num(rect.Width)} {CssValues.Num(rect.Height)}";
}
