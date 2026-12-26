using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Panels;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace Aioros.Avalonia.Html.Vectors;

/// <summary>
/// A path whose figures the model places: a <c>PathGeometry</c> whose <c>PathFigure.StartPoint</c> or whose line, Bézier
/// and quadratic segments' points are bound (Conductor's connectors), drawn as SVG whose size, view box, data and fill
/// rule are slots computed from the path markup those points make, as <see cref="BoundGeometry"/> writes a bound
/// <c>Path.Data</c>. A figure with another segment, a member bound to what the plan cannot read, a transform or a paint
/// that depends on its bounds is left to the plan's other checks.
/// </summary>
internal static class BoundFigures
{
    /// <summary>Writes the path when the model places its figures, and says whether it did.</summary>
    public static bool Writes(HtmlContext context, Shape shape, ParentKind parent)
    {
        if (shape is not Path { Data: PathGeometry { Figures: { Count: > 0 } figures } geometry } || LocalBindings.IsBound(geometry, Geometry.TransformProperty)
            || geometry.Transform is { Value.IsIdentity: false } || !BoundGeometry.Paintable(shape) || Points(figures) is not { } points
            || !points.Any(point => context.Plan.ReadsModel(point.Owner, point.Property)) || Others(figures).Any(static member => LocalBindings.IsBound(member.Item1, member.Item2))
            || Source(context.Plan, geometry, figures, points) is not { } source)
        {
            return false;
        }

        var paints = new SvgPaints { Follows = true };
        Writers.ShapeWriters.FailWhenBound(context, shape, paints: paints);
        foreach (var point in points.Where(point => LocalBindings.IsBound(point.Owner, point.Property)))
        {
            context.Plan.Follow(point.Owner, point.Property);
        }

        Write(context, shape, parent, paints, source, Markup(geometry, figures, points.Select(point => (Point)point.Owner.GetValue(point.Property)!)));
        return true;
    }

    private static void Write(HtmlContext context, Shape shape, ParentKind parent, SvgPaints paints, SlotSpec source, string markup)
    {
        var stretched = shape.Stretch != Stretch.None;
        var argument = string.Create(CultureInfo.InvariantCulture, $"path|{(stretched ? 1 : 0)}|{CssValues.Num(shape.Width)}|{CssValues.Num(shape.Height)}|{(shape.Fill is null ? 0 : 1)}");
        var style = context.Box(shape, parent, size: false);
        style.Append("flex-shrink:0;");
        style.Append(stretched ? Writers.ShapeWriters.Across(shape) : Writers.ShapeWriters.Unscaled(style));
        context.Plan.Literal("<svg width=\"");
        Slot(context, source, markup, Slots.FormatOf("shape-width", argument));
        context.Plan.Literal("\" height=\"");
        Slot(context, source, markup, Slots.FormatOf("shape-height", argument));
        context.Plan.Literal("\" viewBox=\"");
        Slot(context, source, markup, Slots.FormatOf("shape-view", argument));
        context.Plan.Literal($"\"{Writers.ShapeWriters.Preserve(shape.Stretch)} overflow=\"visible\"");
        Writers.ShapeWriters.Classed(context, shape, style);
        context.Plan.Literal("<path d=\"");
        Slot(context, source, markup, Slots.FormatOf("shape-data", argument));
        context.Plan.Literal("\"");
        paints.Write(context.Plan, ShapePaint.Attributes(shape, paints, default, Matrix.Identity, evenOdd: false, nonScaling: stretched));
        context.Plan.Literal(" fill-rule=\"");
        Slot(context, source, markup, Slots.FormatOf("shape-rule", argument));
        context.Plan.Literal("\"/>");
        paints.Write(context.Plan, paints.Beside());
        paints.Write(context.Plan);
        context.Plan.Literal("</svg>");
    }

    /// <summary>A slot of the path's markup in the plan, its value for the model the page is written for otherwise.</summary>
    private static void Slot(HtmlContext context, SlotSpec source, string markup, Format format)
    {
        if (context.Plan.Planning)
        {
            context.Plan.Add(new ValueNode(Slots.Getter(source), format.Formatter) { Source = source, FormatSpec = format.Spec });
            return;
        }

        context.Plan.Text(format.Apply(markup));
    }

    /// <summary>
    /// The slot of the path's markup: its figures as a template whose <c>#</c> marks stand for the points in order, then
    /// the path of each bound point from the current scope, and the values of the constant ones; nothing when a bound
    /// point has no path the plan reads or goes through a converter.
    /// </summary>
    private static SlotSpec? Source(PlanRecorder plan, PathGeometry geometry, PathFigures figures, List<(AvaloniaObject Owner, AvaloniaProperty Property)> points)
    {
        var paths = new string[points.Count];
        for (var index = 0; index < points.Count; index++)
        {
            var (owner, property) = points[index];
            if (!LocalBindings.IsBound(owner, property) || !plan.Planning)
            {
                paths[index] = string.Empty;
                continue;
            }

            if (plan.BoundPath(owner, property) is not { } path || BindingFormats.Converter(LocalBindings.Of(owner, property)!) is not null)
            {
                return null;
            }

            paths[index] = path;
        }

        return new SlotSpec("figures", string.Join('|', [Markup(geometry, figures, points.Select(static _ => default(Point?))), .. paths]))
        {
            Values = [.. points.Select(point => Text((Point)point.Owner.GetValue(point.Property)!))],
        };
    }

    /// <summary>The getter of the path's markup, each point read at its path or, without one, the constant the slot holds.</summary>
    public static ValueGetter Getter(SlotSpec spec, Runtime.Slots.MemberPaths paths)
    {
        var parts = spec.Path!.Split('|');
        var template = parts[0];
        var getters = parts.Skip(1).Select(path => path.Length == 0 ? null : paths.Getter(path)).ToArray();
        var constants = spec.Values.ToArray();
        return scope =>
        {
            var markup = new StringBuilder(template.Length + getters.Length * 8);
            var index = 0;
            foreach (var mark in template)
            {
                if (mark != '#')
                {
                    markup.Append(mark);
                    continue;
                }

                markup.Append(getters[index] is { } getter ? Text(BoundEllipses.PointOf(getter(scope))) : constants[index]);
                index++;
            }

            return markup.ToString();
        };
    }

    /// <summary>The points of the figures in order, or nothing when a figure holds a segment other than a line, a Bézier or a quadratic one.</summary>
    private static List<(AvaloniaObject Owner, AvaloniaProperty Property)>? Points(PathFigures figures)
    {
        var points = new List<(AvaloniaObject, AvaloniaProperty)>();
        foreach (var figure in figures)
        {
            points.Add((figure, PathFigure.StartPointProperty));
            foreach (var segment in figure.Segments ?? [])
            {
                switch (segment)
                {
                    case LineSegment:
                        points.Add((segment, LineSegment.PointProperty));
                        break;
                    case BezierSegment:
                        points.AddRange([(segment, BezierSegment.Point1Property), (segment, BezierSegment.Point2Property), (segment, BezierSegment.Point3Property)]);
                        break;
                    case QuadraticBezierSegment:
                        points.AddRange([(segment, QuadraticBezierSegment.Point1Property), (segment, QuadraticBezierSegment.Point2Property)]);
                        break;
                    default:
                        return null;
                }
            }
        }

        return points;
    }

    /// <summary>The figures' members other than their points, which the slot does not follow.</summary>
    private static IEnumerable<(AvaloniaObject, AvaloniaProperty)> Others(PathFigures figures) =>
        figures.SelectMany(static figure => ((IEnumerable<AvaloniaObject>)[figure, .. figure.Segments ?? []]).SelectMany(static owner =>
            RegisteredProperties.Of(owner.GetType()).Where(static property => property != PathFigure.StartPointProperty && property != LineSegment.PointProperty
                && property != BezierSegment.Point1Property && property != BezierSegment.Point2Property && property != BezierSegment.Point3Property
                && property != QuadraticBezierSegment.Point1Property && property != QuadraticBezierSegment.Point2Property).Select(property => (owner, property))));

    /// <summary>The path markup of the figures with the given points in order, a <c>#</c> for each one missing, after the fill rule as markup states it.</summary>
    private static string Markup(PathGeometry geometry, PathFigures figures, IEnumerable<Point?> points)
    {
        using var values = points.GetEnumerator();
        string Next() => values.MoveNext() && values.Current is { } point ? Text(point) : "#";
        var markup = new StringBuilder(geometry.FillRule == FillRule.EvenOdd ? "F0 " : "F1 ");
        foreach (var figure in figures)
        {
            markup.Append('M').Append(Next());
            foreach (var segment in figure.Segments ?? [])
            {
                markup.Append(segment switch
                {
                    LineSegment => $"L{Next()}",
                    BezierSegment => $"C{Next()} {Next()} {Next()}",
                    _ => $"Q{Next()} {Next()}",
                });
            }

            markup.Append(figure.IsClosed ? "Z" : string.Empty);
        }

        return markup.ToString();
    }

    private static string Markup(PathGeometry geometry, PathFigures figures, IEnumerable<Point> points) => Markup(geometry, figures, points.Select(static point => (Point?)point));

    private static string Text(Point point) => string.Create(CultureInfo.InvariantCulture, $"{point.X:R},{point.Y:R}");
}
