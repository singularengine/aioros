using System.Globalization;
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
/// A path whose geometry is an ellipse the model places: an <c>EllipseGeometry</c> whose <c>Center</c>, <c>RadiusX</c> or
/// <c>RadiusY</c> is bound (Strata's summit tints), drawn as SVG whose size, view box and ellipse are slots computed from
/// the ellipse's bounds as Avalonia's <c>EllipseGeometry</c> builds them, the center less and plus each radius, and sized
/// as <see cref="BoundGeometry"/> sizes a bound geometry. An ellipse with a <c>Rect</c> or a transform, a member bound to
/// what the plan cannot read, or a paint that depends on its bounds is left to the plan's other checks.
/// </summary>
internal static class BoundEllipses
{
    private static readonly AvaloniaProperty[] Placed = [EllipseGeometry.CenterProperty, EllipseGeometry.RadiusXProperty, EllipseGeometry.RadiusYProperty];

    /// <summary>Writes the path when the model places its ellipse, and says whether it did.</summary>
    public static bool Writes(HtmlContext context, Shape shape, ParentKind parent)
    {
        if (shape is not Path { Data: EllipseGeometry ellipse } || !Placed.Any(property => context.Plan.ReadsModel(ellipse, property)) || ellipse.Rect != default
            || LocalBindings.IsBound(ellipse, EllipseGeometry.RectProperty) || LocalBindings.IsBound(ellipse, Geometry.TransformProperty)
            || ellipse.Transform is { Value.IsIdentity: false } || !BoundGeometry.Paintable(shape) || Source(context.Plan, ellipse) is not { } source)
        {
            return false;
        }

        var paints = new SvgPaints { Follows = true };
        Writers.ShapeWriters.FailWhenBound(context, shape, paints: paints);
        foreach (var property in Placed.Where(property => LocalBindings.IsBound(ellipse, property)))
        {
            context.Plan.Follow(ellipse, property);
        }

        Write(context, shape, parent, paints, source, Bounds(ellipse.Center, ellipse.RadiusX, ellipse.RadiusY));
        return true;
    }

    /// <summary>
    /// The slot of the ellipse's bounds: the paths of its bound center and radii from the current scope, and the values of
    /// those that are constant; nothing when a bound one has no path the plan reads.
    /// </summary>
    private static SlotSpec? Source(PlanRecorder plan, EllipseGeometry ellipse)
    {
        var paths = new string[Placed.Length];
        for (var index = 0; index < Placed.Length; index++)
        {
            if (!LocalBindings.IsBound(ellipse, Placed[index]) || !plan.Planning)
            {
                paths[index] = string.Empty;
                continue;
            }

            if (plan.BoundPath(ellipse, Placed[index]) is not { } path || BindingFormats.Converter(LocalBindings.Of(ellipse, Placed[index])!) is not null)
            {
                return null;
            }

            paths[index] = path;
        }

        return new SlotSpec("ellipse", string.Join('|', paths))
        {
            Values = [CssValues.Num(ellipse.Center.X), CssValues.Num(ellipse.Center.Y), CssValues.Num(ellipse.RadiusX), CssValues.Num(ellipse.RadiusY)],
        };
    }

    private static void Write(HtmlContext context, Shape shape, ParentKind parent, SvgPaints paints, SlotSpec source, Rect bounds)
    {
        var stretched = shape.Stretch != Stretch.None;
        var argument = string.Create(CultureInfo.InvariantCulture, $"path|{(stretched ? 1 : 0)}|{CssValues.Num(shape.Width)}|{CssValues.Num(shape.Height)}|{(shape.Fill is null ? 0 : 1)}");
        var style = context.Box(shape, parent, size: false);
        style.Append("flex-shrink:0;");
        style.Append(stretched ? Writers.ShapeWriters.Across(shape) : Writers.ShapeWriters.Unscaled(style));
        context.Plan.Literal("<svg width=\"");
        Slot(context, source, bounds, Slots.FormatOf("shape-width", argument));
        context.Plan.Literal("\" height=\"");
        Slot(context, source, bounds, Slots.FormatOf("shape-height", argument));
        context.Plan.Literal("\" viewBox=\"");
        Slot(context, source, bounds, Slots.FormatOf("shape-view", argument));
        context.Plan.Literal($"\"{Writers.ShapeWriters.Preserve(shape.Stretch)} overflow=\"visible\"");
        Writers.ShapeWriters.Classed(context, shape, style);
        foreach (var part in (string[])["cx", "cy", "rx", "ry"])
        {
            context.Plan.Literal(part == "cx" ? "<ellipse cx=\"" : $"\" {part}=\"");
            Slot(context, source, bounds, Slots.FormatOf("ellipse", part));
        }

        context.Plan.Literal("\"");
        paints.Write(context.Plan, ShapePaint.Attributes(shape, paints, default, Matrix.Identity, evenOdd: false, nonScaling: stretched));
        context.Plan.Literal("/>");
        paints.Write(context.Plan, paints.Beside());
        paints.Write(context.Plan);
        context.Plan.Literal("</svg>");
    }

    /// <summary>A slot of the ellipse's bounds in the plan, its value for the model the page is written for otherwise.</summary>
    private static void Slot(HtmlContext context, SlotSpec source, Rect bounds, Format format)
    {
        if (context.Plan.Planning)
        {
            context.Plan.Add(new ValueNode(Slots.Getter(source), format.Formatter) { Source = source, FormatSpec = format.Spec });
            return;
        }

        context.Plan.Text(format.Apply(bounds));
    }

    /// <summary>The getter of an ellipse's bounds from its center and radii, each read at its path or, without one, the constant the slot holds.</summary>
    public static ValueGetter Getter(SlotSpec spec, Runtime.Slots.MemberPaths paths)
    {
        var parts = spec.Path!.Split('|');
        var center = parts[0].Length == 0 ? null : paths.Getter(parts[0]);
        var radiusX = parts[1].Length == 0 ? null : paths.Getter(parts[1]);
        var radiusY = parts[2].Length == 0 ? null : paths.Getter(parts[2]);
        var fixedCenter = new Point(Number(spec.Values[0]), Number(spec.Values[1]));
        var (fixedX, fixedY) = (Number(spec.Values[2]), Number(spec.Values[3]));
        return scope => Bounds(
            center is null ? fixedCenter : PointOf(center(scope)),
            radiusX is null ? fixedX : LengthOf(radiusX(scope)),
            radiusY is null ? fixedY : LengthOf(radiusY(scope)));
    }

    /// <summary>The formatter of one of an ellipse's attributes (<c>cx</c>, <c>cy</c>, <c>rx</c> or <c>ry</c>) from its bounds, as <see cref="ShapeElements"/> writes a constant one.</summary>
    public static ValueFormatter Formatter(string? part) => value =>
    {
        var bounds = value is Rect rect ? rect : default;
        return CssValues.Num(part switch
        {
            "cx" => bounds.Center.X,
            "cy" => bounds.Center.Y,
            "rx" => bounds.Width / 2,
            _ => bounds.Height / 2,
        });
    };

    private static Rect Bounds(Point center, double radiusX, double radiusY) => new(center.X - radiusX, center.Y - radiusY, radiusX * 2, radiusY * 2);

    /// <summary>A bound center as Avalonia converts it: a point, or text parsed as a point; the origin for anything else.</summary>
    public static Point PointOf(object? value) => value switch
    {
        Point point => point,
        string text when Parsed(text) is { } point => point,
        _ => default,
    };

    private static Point? Parsed(string text)
    {
        try
        {
            return Point.Parse(text);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>A bound radius as Avalonia converts it: a number of any type, or text parsed as one; zero for anything else.</summary>
    private static double LengthOf(object? value) => value switch
    {
        double number => number,
        IConvertible convertible and not string => convertible.ToDouble(CultureInfo.InvariantCulture),
        string text when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) => number,
        _ => 0,
    };

    private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
}
