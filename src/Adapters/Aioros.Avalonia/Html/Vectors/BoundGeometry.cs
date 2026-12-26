using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Panels;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Platform;
using Path = Avalonia.Controls.Shapes.Path;

namespace Aioros.Avalonia.Html.Vectors;

/// <summary>
/// A shape whose geometry the model gives, a bound <c>Polyline.Points</c> or <c>Polygon.Points</c> or a bound
/// <c>Path.Data</c>, drawn as SVG whose size, view box and geometry are slots computed from each model's value as
/// Avalonia's <c>Shape.CalculateSizeAndTransform</c> sizes the shape: its geometry's bounds from the origin without a
/// stretch, the bounds themselves in the view box with one. Path data is written from the markup Avalonia parses
/// (<see cref="PathMarkupParser"/>) and keeps its fill rule. Its paint must not depend on the bounds, so a gradient or
/// image fill or stroke leaves the geometry to the engine. A geometry a converter gives is not one: the plan learns it per
/// value (<see cref="Variants.LearnedValues"/>), so the page's own render writes it as a constant geometry, as the plan does.
/// A stroke's linear gradient relative to the shape's box is a slot of each geometry too (<see cref="SpannedGradients"/>).
/// </summary>
internal static class BoundGeometry
{
    /// <summary>The property that gives the shape's geometry when the model binds it, or nothing.</summary>
    public static AvaloniaProperty? Property(HtmlContext context, Shape shape) => shape switch
    {
        Polyline when context.Plan.ReadsModel(shape, Polyline.PointsProperty) => Polyline.PointsProperty,
        Polygon when context.Plan.ReadsModel(shape, Polygon.PointsProperty) => Polygon.PointsProperty,
        Path when context.Plan.ReadsModel(shape, Path.DataProperty) && !Variants.LearnedValues.Learns(shape, Path.DataProperty) => Path.DataProperty,
        _ => null,
    };

    /// <summary>Whether the shape's paint is the same whatever its bounds: no paint, or solid colors.</summary>
    public static bool Paintable(Shape shape) => (shape.Fill is null or ISolidColorBrush || BoxedGradients.Boxed(shape, Shape.FillProperty))
        && (shape.Stroke is null or ISolidColorBrush || BoxedGradients.Boxed(shape, Shape.StrokeProperty) || SpannedGradients.Argument(shape) is not null);

    /// <summary>The kind of geometry the model gives the shape, as the formatters of its slots name it.</summary>
    internal static string Kind(Shape shape) => shape switch
    {
        Path => "path",
        Polygon => "polygon",
        _ => "polyline",
    };

    /// <summary>The property of the shape's geometry, which a slot of a paint that depends on it reads.</summary>
    internal static AvaloniaProperty Geometric(Shape shape) => shape switch
    {
        Path => Path.DataProperty,
        Polygon => Polygon.PointsProperty,
        _ => Polyline.PointsProperty,
    };

    /// <summary>Writes the shape when the model gives its geometry and its paint does not depend on its bounds, and says whether it did.</summary>
    public static bool Writes(HtmlContext context, Shape shape, ParentKind parent)
    {
        if (Property(context, shape) is not { } property || !Paintable(shape))
        {
            return false;
        }

        var paints = new SvgPaints { Follows = true };
        Writers.ShapeWriters.FailWhenBound(context, shape, pointsFollow: true, paints: paints);
        Write(context, shape, parent, property, paints);
        return true;
    }

    private static void Write(HtmlContext context, Shape shape, ParentKind parent, AvaloniaProperty property, SvgPaints paints)
    {
        var stretched = shape.Stretch != Stretch.None;
        var kind = property == Path.DataProperty ? "path" : property == Polygon.PointsProperty ? "polygon" : "polyline";
        var argument = string.Create(CultureInfo.InvariantCulture, $"{kind}|{(stretched ? 1 : 0)}|{CssValues.Num(shape.Width)}|{CssValues.Num(shape.Height)}|{(shape.Fill is null ? 0 : 1)}");
        var style = context.Box(shape, parent, size: false);
        style.Append("flex-shrink:0;");
        style.Append(stretched ? Writers.ShapeWriters.Across(shape) : Writers.ShapeWriters.Unscaled(style));
        var preserve = Writers.ShapeWriters.Preserve(shape.Stretch);
        context.Plan.Literal("<svg width=\"");
        context.Plan.ModelValue(shape, property, ValueFormat.ShapeWidth, argument);
        context.Plan.Literal("\" height=\"");
        context.Plan.ModelValue(shape, property, ValueFormat.ShapeHeight, argument);
        context.Plan.Literal("\" viewBox=\"");
        context.Plan.ModelValue(shape, property, ValueFormat.ShapeView, argument);
        context.Plan.Literal($"\"{preserve} overflow=\"visible\"");
        Writers.ShapeWriters.Classed(context, shape, style);
        if (kind == "path")
        {
            context.Plan.Literal("<path d=\"");
            context.Plan.ModelValue(shape, property, ValueFormat.ShapeData, argument);
            context.Plan.Literal("\"");
            paints.Write(context.Plan, ShapePaint.Attributes(shape, paints, default, Matrix.Identity, evenOdd: false, nonScaling: stretched));
            context.Plan.Literal(" fill-rule=\"");
            context.Plan.ModelValue(shape, property, ValueFormat.ShapeRule, argument);
            context.Plan.Literal("\"");
        }
        else
        {
            var rule = shape is Polygon polygon ? polygon.FillRule : ((Polyline)shape).FillRule;
            context.Plan.Literal($"<{kind} points=\"");
            context.Plan.ModelValue(shape, property, ValueFormat.Points);
            context.Plan.Literal("\"");
            paints.Write(context.Plan, ShapePaint.Attributes(shape, paints, default, Matrix.Identity, rule == FillRule.EvenOdd, nonScaling: stretched));
        }

        context.Plan.Literal("/>");
        paints.Write(context.Plan, paints.Beside());
        paints.Write(context.Plan);
        context.Plan.Literal("</svg>");
    }

    /// <summary>The formatter of one part of a bound geometry's SVG (<c>width</c>, <c>height</c>, <c>view</c>, <c>data</c> or <c>rule</c>) for the shape the argument describes.</summary>
    public static Aioros.Runtime.Rendering.ValueFormatter Formatter(string part, string? argument)
    {
        var fields = (argument ?? "polyline|0|NaN|NaN|0").Split('|');
        var (kind, stretched, filled) = (fields[0], fields[1] == "1", fields[4] == "1");
        var (width, height) = (Number(fields[2]), Number(fields[3]));
        return part switch
        {
            "width" => value => CssValues.Num(double.IsNaN(width) ? View(Bounds(kind, value), stretched).Width : width),
            "height" => value => CssValues.Num(double.IsNaN(height) ? View(Bounds(kind, value), stretched).Height : height),
            "view" => value => ViewBox(Flat(Fixed(View(Bounds(kind, value), stretched), stretched, width, height))),
            "data" => value => Svg(value).Data,
            _ => value => filled && Svg(value).EvenOdd ? "evenodd" : "nonzero",
        };
    }

    private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static Rect View(Rect bounds, bool stretched) => stretched ? bounds : new Rect(0, 0, Math.Max(bounds.Right, 0), Math.Max(bounds.Bottom, 0));

    /// <summary>An unstretched shape's view box at its own width and height, where Avalonia draws its geometry at its coordinates.</summary>
    private static Rect Fixed(Rect view, bool stretched, double width, double height) =>
        stretched ? view : new Rect(0, 0, double.IsNaN(width) ? view.Width : width, double.IsNaN(height) ? view.Height : height);

    private static Rect Flat(Rect view) => new(view.X, view.Y, view.Width > 0 ? view.Width : 1, view.Height > 0 ? view.Height : 1);

    private static string ViewBox(Rect rect) =>
        $"{CssValues.Num(rect.X)} {CssValues.Num(rect.Y)} {CssValues.Num(rect.Width)} {CssValues.Num(rect.Height)}";

    internal static Rect Bounds(string kind, object? value) => kind == "path"
        ? value is Rect bounds ? bounds : Geometry(value)?.Bounds ?? default
        : value is IEnumerable<Point> points && points.Any()
            ? new Rect(new Point(points.Min(static point => point.X), points.Min(static point => point.Y)), new Point(points.Max(static point => point.X), points.Max(static point => point.Y)))
            : default;

    private static Geometry? Geometry(object? value) => value switch
    {
        Geometry geometry => geometry,
        string { Length: > 0 } text => global::Avalonia.Media.Geometry.Parse(text),
        _ => null,
    };

    /// <summary>The SVG path data of the model's geometry and whether it fills by the even-odd rule, Avalonia's default for path markup.</summary>
    private static SvgPath Svg(object? value)
    {
        switch (value)
        {
            case string { Length: > 0 } text:
                using (var context = new SvgPathContext())
                {
                    using (var parser = new PathMarkupParser(context))
                    {
                        parser.Parse(text);
                    }

                    return new SvgPath(context.Data, context.EvenOdd);
                }

            case PathGeometry { Figures: { } figures } path when path.Transform is null || path.Transform.Value.IsIdentity:
                using (var context = new SvgPathContext())
                {
                    foreach (var figure in figures)
                    {
                        Replay(context, figure);
                    }

                    return new SvgPath(context.Data, path.FillRule == FillRule.EvenOdd);
                }

            case Geometry geometry when SkiaGeometry.Path(geometry) is { } skia:
                return skia;
            default:
                return new SvgPath(string.Empty, false);
        }
    }

    private static void Replay(SvgPathContext context, PathFigure figure)
    {
        context.BeginFigure(figure.StartPoint, figure.IsFilled);
        foreach (var segment in figure.Segments ?? [])
        {
            switch (segment)
            {
                case LineSegment line:
                    context.LineTo(line.Point);
                    break;
                case BezierSegment bezier:
                    context.CubicBezierTo(bezier.Point1, bezier.Point2, bezier.Point3);
                    break;
                case QuadraticBezierSegment quadratic:
                    context.QuadraticBezierTo(quadratic.Point1, quadratic.Point2);
                    break;
                case ArcSegment arc:
                    context.ArcTo(arc.Point, arc.Size, arc.RotationAngle, arc.IsLargeArc, arc.SweepDirection);
                    break;
                case PolyLineSegment lines:
                    foreach (var point in lines.Points)
                    {
                        context.LineTo(point);
                    }

                    break;
                case PolyBezierSegment { Points: { } curve }:
                    for (var index = 0; index + 2 < curve.Count; index += 3)
                    {
                        context.CubicBezierTo(curve[index], curve[index + 1], curve[index + 2]);
                    }

                    break;
            }
        }

        context.EndFigure(figure.IsClosed);
    }

    /// <summary>A geometry context that writes the figures it is given as SVG path data.</summary>
    private sealed class SvgPathContext : IGeometryContext
    {
        private readonly StringBuilder _data = new();

        public string Data => _data.ToString().TrimEnd();

        public bool EvenOdd { get; private set; } = true;

        public void ArcTo(Point point, Size size, double rotationAngle, bool isLargeArc, SweepDirection sweepDirection, bool isStroked = true) =>
            _data.Append(CultureInfo.InvariantCulture, $"A{Num(size.Width)} {Num(size.Height)} {Num(rotationAngle)} {(isLargeArc ? 1 : 0)} {(sweepDirection == SweepDirection.Clockwise ? 1 : 0)} {Num(point.X)} {Num(point.Y)}");

        public void BeginFigure(Point startPoint, bool isFilled = true) => _data.Append(CultureInfo.InvariantCulture, $"M{Num(startPoint.X)} {Num(startPoint.Y)}");

        public void CubicBezierTo(Point controlPoint1, Point controlPoint2, Point endPoint, bool isStroked = true) =>
            _data.Append(CultureInfo.InvariantCulture, $"C{Num(controlPoint1.X)} {Num(controlPoint1.Y)} {Num(controlPoint2.X)} {Num(controlPoint2.Y)} {Num(endPoint.X)} {Num(endPoint.Y)}");

        public void QuadraticBezierTo(Point controlPoint, Point endPoint, bool isStroked = true) =>
            _data.Append(CultureInfo.InvariantCulture, $"Q{Num(controlPoint.X)} {Num(controlPoint.Y)} {Num(endPoint.X)} {Num(endPoint.Y)}");

        public void LineTo(Point point, bool isStroked = true) => _data.Append(CultureInfo.InvariantCulture, $"L{Num(point.X)} {Num(point.Y)}");

        public void EndFigure(bool isClosed) => _data.Append(isClosed ? "Z" : string.Empty);

        public void SetFillRule(FillRule fillRule) => EvenOdd = fillRule == FillRule.EvenOdd;

        public void Dispose()
        {
        }

        private static string Num(double value) => CssValues.Num(Math.Round(value, 3));
    }
}
