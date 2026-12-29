using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Avalonia;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Vectors;

/// <summary>
/// A gradient the model gives a shape, written from each model's brush with no geometry. Points in absolute units are
/// the geometry's own coordinates, SVG's <c>userSpaceOnUse</c>; a fill's points relative to the shape place it on its
/// geometry's bounds as SVG's <c>objectBoundingBox</c> does, exactly for a linear gradient along one axis and a radial
/// one whose radii are the same fraction of each side, the box's scale keeping their lines where Skia draws them. Its
/// definition is a <c>&lt;defs&gt;</c> beside the shape and its paint a reference to it, named by the definition's hash,
/// so items whose models give the same gradient share it. A box shape drawn at its own size places a linear gradient's
/// relative points on its target rect in user space, at any angle and on its stroke as well (MEDIA-283). Another gradient
/// (at an angle in a stretched box, a stroke's relative one elsewhere, a transform), an image or a conic gradient depends
/// on the geometry and has none.
/// </summary>
internal static class BoxedGradients
{
    /// <summary>The brushes these units do not write, as a failure names them.</summary>
    public const string Unboxed = "a gradient at an angle across a box the shape's drawing is stretched over, a stroke's gradient in it, a transform, an image or a conic gradient";

    /// <summary>
    /// The paint of the value a followed slot reads: none, a solid color, or such a gradient; any other brush is a plan
    /// miss naming it, so the page is rendered by the engine as Avalonia draws it.
    /// </summary>
    public static string Followed(object? value, string? argument, Func<object?, string> solid) => value switch
    {
        null or ISolidColorBrush or not IBrush => solid(value),
        _ => Paint(value, argument) ?? throw new Aioros.Runtime.Rendering.PlanMissException($"a shape's {(argument is ['s', ..] ? "stroke" : "fill")} the model gives as a brush whose SVG paint depends on the shape's geometry: {Unboxed}"),
    };

    /// <summary>
    /// The argument of the shape's paint slots: whether the paint is its stroke, whether the shape stretches its geometry,
    /// and, for a box shape drawn at its own size, the rect Avalonia places the paint's relative points on (MEDIA-283).
    /// </summary>
    public static string Argument(Shape shape, AvaloniaProperty property) =>
        (property == Shape.StrokeProperty ? "s" : "f") + (shape.Stretch == Stretch.None ? "0" : "1") + Target(shape, property);

    /// <summary>
    /// The target rect of a box shape drawn at its own size, whose drawing is not stretched over another box: its geometry's
    /// bounds for a fill, inflated by half the thickness for a stroke, as Skia places a brush (<c>DrawingContextImpl</c>
    /// creates the paint on the geometry's bounds, the pen's on them widened by the stroke); nothing for another shape.
    /// </summary>
    private static string Target(Shape shape, AvaloniaProperty property)
    {
        if (shape is not (Rectangle or Ellipse) || Writers.ShapeWriters.Resized(shape) || shape.DefiningGeometry is not { Bounds: var bounds })
        {
            return string.Empty;
        }

        var target = property == Shape.StrokeProperty ? bounds.Inflate(shape.StrokeThickness / 2) : bounds;
        return string.Create(CultureInfo.InvariantCulture, $"@{CssValues.Num(target.X)},{CssValues.Num(target.Y)},{CssValues.Num(target.Width)},{CssValues.Num(target.Height)}");
    }

    /// <summary>Whether the shape's paint is a gradient these units write.</summary>
    public static bool Boxed(Shape shape, AvaloniaProperty property) => Definition(shape.GetValue(property) as IBrush, Argument(shape, property)) is not null;

    /// <summary>The paint of the brush: a reference to its definition, null for a brush that is not such a gradient.</summary>
    public static string? Paint(object? value, string? argument) =>
        Definition(value as IBrush, argument) is { } definition ? $"url(#{Id(definition)})" : null;

    /// <summary>The definitions of the brush in their <c>&lt;defs&gt;</c>, nothing for a brush that is not such a gradient.</summary>
    public static string Defs(object? value, string? argument) =>
        Definition(value as IBrush, argument) is { } definition ? $"<defs>{definition.Replace(" id=\"\"", $" id=\"{Id(definition)}\"", StringComparison.Ordinal)}</defs>" : string.Empty;

    private static string Id(string definition) => "vb" + CssValues.Hash(definition);

    private static string? Definition(IBrush? brush, string? argument)
    {
        var (stroke, stretched) = (argument is ['s', ..], argument is [_, '1', ..]);
        return brush switch
        {
            { Transform: { } transform } when !transform.Value.IsIdentity => null,
            ILinearGradientBrush { GradientStops.Count: > 0 } linear when Placed(argument) is { } target
                && linear.StartPoint.Unit == RelativeUnit.Relative && linear.EndPoint.Unit == RelativeUnit.Relative
                && (stroke || !(Same(linear.StartPoint.Point.X, linear.EndPoint.Point.X) || Same(linear.StartPoint.Point.Y, linear.EndPoint.Point.Y))) =>
                $"<linearGradient id=\"\"{Absolute} x1=\"{CssValues.Num(target.X + (linear.StartPoint.Point.X * target.Width))}\" y1=\"{CssValues.Num(target.Y + (linear.StartPoint.Point.Y * target.Height))}\" x2=\"{CssValues.Num(target.X + (linear.EndPoint.Point.X * target.Width))}\" y2=\"{CssValues.Num(target.Y + (linear.EndPoint.Point.Y * target.Height))}\"{Spread(linear)}>{Stops(linear)}</linearGradient>",
            ILinearGradientBrush { GradientStops.Count: > 0 } linear when Units(stroke, stretched, linear.StartPoint.Unit, linear.EndPoint.Unit) is { } units
                && (units == Absolute || Same(linear.StartPoint.Point.X, linear.EndPoint.Point.X) || Same(linear.StartPoint.Point.Y, linear.EndPoint.Point.Y)) =>
                $"<linearGradient id=\"\"{units} x1=\"{CssValues.Num(linear.StartPoint.Point.X)}\" y1=\"{CssValues.Num(linear.StartPoint.Point.Y)}\" x2=\"{CssValues.Num(linear.EndPoint.Point.X)}\" y2=\"{CssValues.Num(linear.EndPoint.Point.Y)}\"{Spread(linear)}>{Stops(linear)}</linearGradient>",
            IRadialGradientBrush { GradientStops.Count: > 0 } radial when Units(stroke, stretched, radial.Center.Unit, radial.GradientOrigin.Unit, radial.RadiusX.Unit, radial.RadiusY.Unit) is { } units
                && Same(radial.RadiusX.Scalar, radial.RadiusY.Scalar) =>
                $"<radialGradient id=\"\"{units} cx=\"{CssValues.Num(radial.Center.Point.X)}\" cy=\"{CssValues.Num(radial.Center.Point.Y)}\" r=\"{CssValues.Num(radial.RadiusX.Scalar)}\"{Focus(radial)}{Spread(radial)}>{Stops(radial)}</radialGradient>",
            _ => null,
        };
    }

    /// <summary>The target rect an argument carries (<see cref="Target"/>), in whose user space relative points are placed as Avalonia places them, at any angle.</summary>
    private static Rect? Placed(string? argument) =>
        argument?.IndexOf('@', StringComparison.Ordinal) is >= 0 and var at && argument[(at + 1)..].Split(',') is [var x, var y, var width, var height]
            ? new Rect(Number(x), Number(y), Number(width), Number(height))
            : null;

    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    private static bool Same(double one, double other) => Math.Abs(one - other) < 1e-9;

    private const string Absolute = " gradientUnits=\"userSpaceOnUse\"";

    private static string? Units(bool stroke, bool stretched, params ReadOnlySpan<RelativeUnit> units)
    {
        if (!units.ContainsAnyExcept(RelativeUnit.Absolute))
        {
            return stretched ? null : Absolute;
        }

        return stroke || units.ContainsAnyExcept(RelativeUnit.Relative) ? null : string.Empty;
    }

    private static string Focus(IRadialGradientBrush radial) => radial.GradientOrigin.Point == radial.Center.Point
        ? string.Empty
        : $" fx=\"{CssValues.Num(radial.GradientOrigin.Point.X)}\" fy=\"{CssValues.Num(radial.GradientOrigin.Point.Y)}\"";

    internal static string Spread(IGradientBrush brush) => brush.SpreadMethod switch
    {
        GradientSpreadMethod.Reflect => " spreadMethod=\"reflect\"",
        GradientSpreadMethod.Repeat => " spreadMethod=\"repeat\"",
        _ => string.Empty,
    };

    internal static string Stops(IGradientBrush brush)
    {
        var stops = new StringBuilder();
        foreach (var stop in brush.GradientStops)
        {
            var alpha = stop.Color.A / 255.0 * brush.Opacity;
            stops.Append(CultureInfo.InvariantCulture, $"<stop offset=\"{CssValues.Num(Math.Clamp(stop.Offset, 0, 1))}\" stop-color=\"{CssValues.Color(Color.FromRgb(stop.Color.R, stop.Color.G, stop.Color.B))}\"");
            stops.Append(alpha < 1 ? $" stop-opacity=\"{CssValues.Num(alpha)}\"" : string.Empty);
            stops.Append("/>");
        }

        return stops.ToString();
    }
}
