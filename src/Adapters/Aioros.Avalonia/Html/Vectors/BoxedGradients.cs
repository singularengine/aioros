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
/// so items whose models give the same gradient share it. Another gradient (at an angle in the box, a stroke's
/// relative one, whose box the stroke widens, a transform), an image or a conic gradient depends on the geometry and has none.
/// </summary>
internal static class BoxedGradients
{
    /// <summary>The brushes these units do not write, as a failure names them.</summary>
    public const string Unboxed = "a gradient at an angle across the shape's box, a stroke's gradient in it, a transform, an image or a conic gradient";

    /// <summary>
    /// The paint of the value a followed slot reads: none, a solid color, or such a gradient; any other brush is a plan
    /// miss naming it, so the page is rendered by the engine as Avalonia draws it.
    /// </summary>
    public static string Followed(object? value, string? argument, Func<object?, string> solid) => value switch
    {
        null or ISolidColorBrush or not IBrush => solid(value),
        _ => Paint(value, argument) ?? throw new Aioros.Runtime.Rendering.PlanMissException($"a shape's {(argument is ['s', ..] ? "stroke" : "fill")} the model gives as a brush whose SVG paint depends on the shape's geometry: {Unboxed}"),
    };

    /// <summary>The argument of the shape's paint slots: whether the paint is its stroke, and whether the shape stretches its geometry.</summary>
    public static string Argument(Shape shape, AvaloniaProperty property) =>
        (property == Shape.StrokeProperty ? "s" : "f") + (shape.Stretch == Stretch.None ? "0" : "1");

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
        var (stroke, stretched) = (argument is ['s', ..], argument is [_, '1']);
        return brush switch
        {
            { Transform: { } transform } when !transform.Value.IsIdentity => null,
            ILinearGradientBrush { GradientStops.Count: > 0 } linear when Units(stroke, stretched, linear.StartPoint.Unit, linear.EndPoint.Unit) is { } units
                && (units == Absolute || Same(linear.StartPoint.Point.X, linear.EndPoint.Point.X) || Same(linear.StartPoint.Point.Y, linear.EndPoint.Point.Y)) =>
                $"<linearGradient id=\"\"{units} x1=\"{CssValues.Num(linear.StartPoint.Point.X)}\" y1=\"{CssValues.Num(linear.StartPoint.Point.Y)}\" x2=\"{CssValues.Num(linear.EndPoint.Point.X)}\" y2=\"{CssValues.Num(linear.EndPoint.Point.Y)}\"{Spread(linear)}>{Stops(linear)}</linearGradient>",
            IRadialGradientBrush { GradientStops.Count: > 0 } radial when Units(stroke, stretched, radial.Center.Unit, radial.GradientOrigin.Unit, radial.RadiusX.Unit, radial.RadiusY.Unit) is { } units
                && Same(radial.RadiusX.Scalar, radial.RadiusY.Scalar) =>
                $"<radialGradient id=\"\"{units} cx=\"{CssValues.Num(radial.Center.Point.X)}\" cy=\"{CssValues.Num(radial.Center.Point.Y)}\" r=\"{CssValues.Num(radial.RadiusX.Scalar)}\"{Focus(radial)}{Spread(radial)}>{Stops(radial)}</radialGradient>",
            _ => null,
        };
    }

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
