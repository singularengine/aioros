using System.Globalization;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using SkiaSharp;

namespace Aioros.Avalonia.Html.Vectors;

/// <summary>
/// An arc whose start or sweep angle the model gives: its box is the same for every model, so its element is a slot
/// computed from the angle as Avalonia's <c>Arc.CreateDefiningGeometry</c> builds it (a whole ring is an ellipse, a zero
/// sweep an empty path, any other sweep one clockwise arc from the lesser angle to the greater), drawn as its Skia backend
/// draws an arc, so the slot writes the path data the engine writes. A linear gradient stroke is laid over the geometry's
/// bounds (the stroke path's tight bounds, as Skia's geometry gives them, widened by half the stroke), which the angle
/// moves, so its definition is a second slot written where the shape's definitions go (MEDIA-257).
/// </summary>
internal static partial class BoundArcs
{
    private const char Mark = '\u0002';

    /// <summary>
    /// The angle of an arc the plan writes that the model gives, when it gives exactly one of the two and the arc's paint
    /// is solid or a linear gradient stroke; nothing otherwise.
    /// </summary>
    public static AvaloniaProperty? Angle(PlanRecorder plan, Shape shape) => shape is not Arc arc || !plan.Planning || !(BoundGeometry.Paintable(arc) || Graded(arc)) ? null :
        (plan.ReadsModel(arc, Arc.StartAngleProperty), plan.ReadsModel(arc, Arc.SweepAngleProperty)) switch
        {
            (true, false) => Arc.StartAngleProperty,
            (false, true) => Arc.SweepAngleProperty,
            _ => null,
        };

    /// <summary>
    /// Writes the start of the arc's element as its slot when the model gives its angle, and returns the rest of its
    /// markup for the caller to write; the markup itself for any other shape.
    /// </summary>
    public static string Slotted(PlanRecorder plan, Shape shape, AvaloniaProperty? angle, ShapeElement element, string markup, Size size, SvgPaints paints)
    {
        if (angle is null || shape is not Arc arc || !markup.StartsWith($"<{element.Tag}{element.Attributes}", StringComparison.Ordinal))
        {
            return markup;
        }

        var tail = markup[(element.Tag.Length + element.Attributes.Length + 1)..];
        if (!Graded(arc))
        {
            plan.Literal("<");
            plan.ModelValue(arc, angle, ValueFormat.ArcElement, Argument(arc, size, angle));
            return tail;
        }

        if (Gradient(arc, paints, tail) is not { } gradient)
        {
            plan.Fail($"Arc.{angle.Name} is bound, and its stroke's gradient is not one the plan draws");
            return markup;
        }

        plan.Literal("<");
        plan.ModelValue(arc, angle, ValueFormat.ArcElement, Argument(arc, size, angle) + gradient);
        return string.Empty;
    }

    /// <summary>Writes the definitions of an arc whose stroke's gradient its angle moves as their slot, and says whether it did; the caller writes the shape's definitions otherwise.</summary>
    public static bool WritesDefinitions(PlanRecorder plan, Shape shape, AvaloniaProperty? angle, SvgPaints paints, Size size, string tail)
    {
        if (angle is null || shape is not Arc arc || !Graded(arc) || Gradient(arc, paints, tail) is not { } gradient)
        {
            return false;
        }

        plan.ModelValue(arc, angle, ValueFormat.ArcDefinitions, Argument(arc, size, angle) + gradient);
        return true;
    }

    private static bool Graded(Arc arc) =>
        arc.Stroke is ILinearGradientBrush { GradientStops.Count: > 0, Transform: null } && arc.Fill is null or ISolidColorBrush && arc.StrokeThickness > 0;

    /// <summary>The gradient's part of the slot's argument: its points, the rest of its definition and the element's paint with the gradient's reference marked; nothing when the shape's definitions hold anything else.</summary>
    private static string? Gradient(Arc arc, SvgPaints paints, string tail)
    {
        var brush = (ILinearGradientBrush)arc.Stroke!;
        if (Defined().Match(paints.Definitions) is not { Success: true } found || tail.Contains(Mark, StringComparison.Ordinal))
        {
            return null;
        }

        var reference = $"url(#{found.Groups["id"].Value})";
        var at = tail.IndexOf(reference, StringComparison.Ordinal);
        if (at < 0 || tail.IndexOf(reference, at + 1, StringComparison.Ordinal) >= 0)
        {
            return null;
        }

        var marked = tail.Replace(reference, Mark.ToString(), StringComparison.Ordinal);
        return string.Create(CultureInfo.InvariantCulture, $"|{Point(brush.StartPoint)}|{Point(brush.EndPoint)}|{found.Groups["rest"].Value}|{marked}");
    }

    private static string Point(RelativePoint point) => string.Create(CultureInfo.InvariantCulture,
        $"{point.Point.X.ToString("R", CultureInfo.InvariantCulture)},{point.Point.Y.ToString("R", CultureInfo.InvariantCulture)},{(point.Unit == RelativeUnit.Absolute ? "a" : "r")}");

    /// <summary>The argument of the arc's slot: its size, its stroke thickness, which angle the model gives and the other one.</summary>
    private static string Argument(Arc arc, Size size, AvaloniaProperty angle) => string.Create(CultureInfo.InvariantCulture,
        $"{CssValues.Num(size.Width)}|{CssValues.Num(size.Height)}|{arc.StrokeThickness.ToString("R", CultureInfo.InvariantCulture)}|{(angle == Arc.StartAngleProperty ? "start" : "sweep")}|{(angle == Arc.StartAngleProperty ? arc.SweepAngle : arc.StartAngle).ToString("R", CultureInfo.InvariantCulture)}");

    /// <summary>The formatter of the arc's element (its tag and geometric attributes, and with a gradient stroke the rest of it) or of its definitions, for the bound angle's value.</summary>
    public static Runtime.Rendering.ValueFormatter Formatter(string? argument, bool definitions)
    {
        var fields = (argument ?? "100|100|0|sweep|0").Split('|');
        var (width, height, thickness) = (Number(fields[0]), Number(fields[1]), Number(fields[2]));
        var (sweeps, other) = (fields[3] == "sweep", Number(fields[4]));
        var gradient = fields.Length > 8 ? new Stroke(Relative(fields[5]), Relative(fields[6]), fields[7], fields[8]) : null;
        return value =>
        {
            var bound = value is null ? 0 : Convert.ToDouble(value, CultureInfo.InvariantCulture);
            var (element, bounds) = Element(width, height, thickness, sweeps ? other : bound, sweeps ? bound : other);
            if (gradient is null)
            {
                return element;
            }

            var target = bounds.Inflate(thickness / 2);
            var (start, end) = (gradient.Start.ToPixels(target), gradient.End.ToPixels(target));
            var definition = string.Create(CultureInfo.InvariantCulture, $"<linearGradient id=\"\" gradientUnits=\"userSpaceOnUse\" x1=\"{CssValues.Num(start.X)}\" y1=\"{CssValues.Num(start.Y)}\" x2=\"{CssValues.Num(end.X)}\" y2=\"{CssValues.Num(end.Y)}\"{gradient.Rest}");
            var id = "vg" + CssValues.Hash(definition);
            return definitions
                ? $"<defs>{definition.Replace(" id=\"\"", $" id=\"{id}\"", StringComparison.Ordinal)}</defs>"
                : element + gradient.Paint.Replace(Mark.ToString(), $"url(#{id})", StringComparison.Ordinal);
        };
    }

    private static (string Element, Rect Bounds) Element(double width, double height, double thickness, double start, double sweep)
    {
        var angle1 = start * (Math.PI / 180d);
        var angle2 = angle1 + (sweep * (Math.PI / 180d));
        var (from, to) = (Math.Min(angle1, angle2), Math.Max(angle1, angle2));
        var (centerX, centerY) = (width / 2, height / 2);
        var (radiusX, radiusY) = (Math.Max(width - thickness, 0) / 2, Math.Max(height - thickness, 0) / 2);
        if (Normal(from).CompareTo(Normal(to)) == 0 && from.CompareTo(to) != 0)
        {
            var ring = new Rect(centerX - radiusX, centerY - radiusY, radiusX * 2, radiusY * 2);
            return (string.Create(CultureInfo.InvariantCulture, $"ellipse cx=\"{CssValues.Num(centerX)}\" cy=\"{CssValues.Num(centerY)}\" rx=\"{CssValues.Num(radiusX)}\" ry=\"{CssValues.Num(radiusY)}\""), ring);
        }

        using var path = new SKPath();
        if (sweep.CompareTo(0d) != 0)
        {
            path.MoveTo((float)((radiusX * Math.Cos(from)) + centerX), (float)((radiusY * Math.Sin(from)) + centerY));
            path.ArcTo((float)radiusX, (float)radiusY, 0f, Normal(to - from) >= Math.PI ? SKPathArcSize.Large : SKPathArcSize.Small, SKPathDirection.Clockwise, (float)((radiusX * Math.Cos(to)) + centerX), (float)((radiusY * Math.Sin(to)) + centerY));
        }

        var tight = path.TightBounds;
        return ($"path d=\"{path.ToSvgPathData()}\"", new Rect(tight.Left, tight.Top, tight.Width, tight.Height));
    }

    private static RelativePoint Relative(string text)
    {
        var parts = text.Split(',');
        return new RelativePoint(Number(parts[0]), Number(parts[1]), parts[2] == "a" ? RelativeUnit.Absolute : RelativeUnit.Relative);
    }

    private static double Normal(double angle) => ((angle % (Math.PI * 2)) + (Math.PI * 2)) % (Math.PI * 2);

    private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    [GeneratedRegex("^<linearGradient id=\"(?<id>vg[^\"]+)\" gradientUnits=\"userSpaceOnUse\" x1=\"[^\"]*\" y1=\"[^\"]*\" x2=\"[^\"]*\" y2=\"[^\"]*\"(?<rest>[^|]*?</linearGradient>)$", RegexOptions.CultureInvariant)]
    private static partial Regex Defined();

    private sealed record Stroke(RelativePoint Start, RelativePoint End, string Rest, string Paint);
}
