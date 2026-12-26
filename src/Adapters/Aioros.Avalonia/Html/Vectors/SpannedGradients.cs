using System.Globalization;
using Aioros.Avalonia.Html.Looks;
using Avalonia;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Vectors;

/// <summary>
/// A stroke's linear gradient whose points are relative to the shape's box when the model gives the shape's geometry
/// (Kiln's firing curve): Avalonia spans it over the geometry's bounds widened by half the stroke's thickness, as
/// <see cref="ShapePaint"/> writes it for a constant geometry, a box that moves with each geometry, so its definition and
/// its reference are slots of the geometry, the gradient in <c>userSpaceOnUse</c> at that box, named by its hash.
/// </summary>
internal static class SpannedGradients
{
    /// <summary>The argument of the slots of the shape's stroke, or nothing when its stroke is not such a gradient on an unstretched shape.</summary>
    public static string? Argument(Shape shape) =>
        shape is Polyline or Polygon or global::Avalonia.Controls.Shapes.Path && shape is { Stretch: Stretch.None, StrokeThickness: > 0, Stroke: ILinearGradientBrush { GradientStops.Count: > 0 } linear }
        && linear.Transform is null or { Value.IsIdentity: true }
        && linear.StartPoint.Unit == RelativeUnit.Relative && linear.EndPoint.Unit == RelativeUnit.Relative
        && !linear.GradientStops.OfType<GradientStop>().Any(static stop => Plans.LocalBindings.IsBound(stop, GradientStop.ColorProperty))
            ? string.Join('|', BoundGeometry.Kind(shape), CssValues.Num(shape.StrokeThickness), CssValues.Num(linear.StartPoint.Point.X), CssValues.Num(linear.StartPoint.Point.Y),
                CssValues.Num(linear.EndPoint.Point.X), CssValues.Num(linear.EndPoint.Point.Y), BoxedGradients.Spread(linear), BoxedGradients.Stops(linear))
            : null;

    /// <summary>The formatter of the gradient's definition, or with <paramref name="id"/> of its id, for the geometry a value gives.</summary>
    public static Aioros.Runtime.Rendering.ValueFormatter Formatter(string? argument, bool id) => value =>
    {
        var definition = Definition(argument ?? string.Empty, value);
        var name = "vs" + CssValues.Hash(definition);
        return id ? name : $"<defs>{definition.Replace(" id=\"\"", $" id=\"{name}\"", StringComparison.Ordinal)}</defs>";
    };

    private static string Definition(string argument, object? value)
    {
        var fields = argument.Split('|', 8);
        var box = BoundGeometry.Bounds(fields[0], value).Inflate(Number(fields[1]) / 2);
        var (x1, y1) = (box.X + (Number(fields[2]) * box.Width), box.Y + (Number(fields[3]) * box.Height));
        var (x2, y2) = (box.X + (Number(fields[4]) * box.Width), box.Y + (Number(fields[5]) * box.Height));
        return $"<linearGradient id=\"\" gradientUnits=\"userSpaceOnUse\" x1=\"{CssValues.Num(x1)}\" y1=\"{CssValues.Num(y1)}\" x2=\"{CssValues.Num(x2)}\" y2=\"{CssValues.Num(y2)}\"{fields[6]}>{fields[7]}</linearGradient>";
    }

    private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
}
