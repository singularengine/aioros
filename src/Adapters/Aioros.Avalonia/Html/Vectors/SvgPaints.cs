using System.Globalization;
using System.Text;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Html.Looks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Aioros.Avalonia.Html.Vectors;

/// <summary>
/// The paints of one <c>&lt;svg&gt;</c>: a solid brush is its color, a linear or radial gradient brush a gradient in its
/// <c>&lt;defs&gt;</c> placed as Avalonia's Skia renderer places it, in user space on the target rect (the geometry's
/// bounds for a fill, inflated by half the thickness for a stroke), with its spread method, its transform about its
/// transform origin and its opacity folded into the stops; an image brush a pattern of its bitmap (<see cref="Pattern"/>).
/// A paint the model gives a shape is a slot, a gradient in the shape's box with its definition beside the shape
/// (<see cref="BoxedGradients"/>).
/// </summary>
internal sealed class SvgPaints
{
    private readonly StringBuilder _defs = new();
    private readonly HashSet<string> _written = new(StringComparer.Ordinal);
    private readonly List<(AvaloniaObject Target, AvaloniaProperty Property, Plans.ValueFormat Format, string? Argument)> _bound = [];

    /// <summary>
    /// Whether a stop whose color the model gives, and a shape's solid fill or stroke that it gives, is written as a slot
    /// (<see cref="Write(Plans.PlanRecorder, string)"/>), a stop's color with its alpha in <c>stop-color</c>; otherwise the
    /// value is the compiled model's and the plan reports the binding it does not follow.
    /// </summary>
    public bool Follows { get; init; }

    /// <summary>Writes the definitions in their <c>&lt;defs&gt;</c>, each stop whose color the model gives a slot.</summary>
    public void Write(Plans.PlanRecorder plan) => Write(plan, Defs);

    /// <summary>Writes markup these paints made, each value the model gives (<see cref="Slot"/>) a slot.</summary>
    public void Write(Plans.PlanRecorder plan, string markup)
    {
        var from = 0;
        for (var mark = markup.IndexOf(Bound, StringComparison.Ordinal); mark >= 0; mark = markup.IndexOf(Bound, from, StringComparison.Ordinal))
        {
            plan.Literal(markup[from..mark]);
            var end = markup.IndexOf(Bound, mark + 1, StringComparison.Ordinal);
            var (target, property, format, argument) = _bound[int.Parse(markup.AsSpan(mark + 1, end - mark - 1), CultureInfo.InvariantCulture)];
            plan.Value(target, property, format, argument);
            from = end + 1;
        }

        plan.Literal(markup[from..]);
    }

    /// <summary>The mark of a value the model gives, which <see cref="Write(Plans.PlanRecorder, string)"/> writes as its slot.</summary>
    public string Slot(AvaloniaObject target, AvaloniaProperty property, Plans.ValueFormat format, string? argument = null)
    {
        _bound.Add((target, property, format, argument));
        return string.Create(CultureInfo.InvariantCulture, $"{Bound}{_bound.Count - 1}{Bound}");
    }

    /// <summary>Whether the shape's paint is followed as a slot: it is bound to the model and its value is a solid color or none, whose SVG paint does not depend on the geometry.</summary>
    public bool Followed(global::Avalonia.Controls.Shapes.Shape shape, AvaloniaProperty property) =>
        Follows && Plans.LocalBindings.IsBound(shape, property) && shape.GetValue(property) is var value && (value is null or ISolidColorBrush || BoxedGradients.Boxed(shape, property));

    private readonly List<string> _pending = [];

    /// <summary>The slot of a followed paint's definitions (<see cref="BoxedGradients"/>), written beside the shape by <see cref="Beside"/>.</summary>
    public string FollowedPaint(global::Avalonia.Controls.Shapes.Shape shape, AvaloniaProperty property)
    {
        var argument = BoxedGradients.Argument(shape, property);
        _pending.Add(Slot(shape, property, Plans.ValueFormat.SvgPaintDefs, argument));
        return Slot(shape, property, Plans.ValueFormat.SvgPaint, argument);
    }

    /// <summary>The paint of a constant gradient on a shape whose geometry the model gives, in the shape's box, its definitions written beside the shape; null for another brush.</summary>
    public string? Boxed(global::Avalonia.Controls.Shapes.Shape shape, AvaloniaProperty property)
    {
        var argument = BoxedGradients.Argument(shape, property);
        if (BoxedGradients.Paint(shape.GetValue(property), argument) is not { } paint)
        {
            if (property != global::Avalonia.Controls.Shapes.Shape.StrokeProperty || SpannedGradients.Argument(shape) is not { } spanned)
            {
                return null;
            }

            var geometric = BoundGeometry.Geometric(shape);
            _pending.Add(Slot(shape, geometric, Plans.ValueFormat.SpannedGradient, spanned));
            return $"url(#{Slot(shape, geometric, Plans.ValueFormat.SpannedGradientId, spanned)})";
        }

        _pending.Add(BoxedGradients.Defs(shape.GetValue(property), argument));
        return paint;
    }

    /// <summary>The definitions of the paints followed since the last call, to write after the shape's element.</summary>
    public string Beside()
    {
        var beside = string.Concat(_pending);
        _pending.Clear();
        return beside;
    }

    private const string Bound = "\u0001";

    public string Defs => _defs.Length == 0 ? string.Empty : $"<defs>{_defs}</defs>";

    /// <summary>The definitions written so far, without their <c>&lt;defs&gt;</c>.</summary>
    public string Definitions => _defs.ToString();

    /// <summary>The paint of <paramref name="brush"/> on <paramref name="target"/>, mapped into the element's user space by <paramref name="toUser"/>; null for no paint.</summary>
    public string? Paint(IBrush? brush, Rect target, Matrix toUser) => brush switch
    {
        ILinearGradientBrush linear when linear.GradientStops.Count > 0 => Reference(Linear(linear, target, toUser)),
        IRadialGradientBrush radial when radial.GradientStops.Count > 0 && target.Width > 0 => Reference(Radial(radial, target, toUser)),
        IImageBrush { Source: Bitmap bitmap } image when target.Width > 0 && target.Height > 0 => $"url(#{Define("vp", Pattern(image, bitmap, target, toUser))})",
        _ => CssValues.Brush(brush),
    };

    /// <summary>
    /// The reference of an effect on a shape of the drawing as an SVG filter over the region, its blur Skia's deviation
    /// (<see cref="EffectStyles.Sigma"/>) as the CSS filter of a box writes it, in sRGB as Skia blends; null for none.
    /// </summary>
    public string? Filter(IEffect? effect, Rect region)
    {
        var primitive = effect switch
        {
            IBlurEffect { Radius: > 0 } blur => string.Create(CultureInfo.InvariantCulture, $"<feGaussianBlur stdDeviation=\"{CssValues.Num(EffectStyles.Sigma(blur.Radius))}\"/>"),
            IDropShadowEffect shadow => string.Create(CultureInfo.InvariantCulture, $"<feDropShadow dx=\"{CssValues.Num(shadow.OffsetX)}\" dy=\"{CssValues.Num(shadow.OffsetY)}\" stdDeviation=\"{CssValues.Num(EffectStyles.Sigma(shadow.BlurRadius))}\" flood-color=\"{CssValues.Color(Color.FromRgb(shadow.Color.R, shadow.Color.G, shadow.Color.B))}\" flood-opacity=\"{CssValues.Num(Math.Clamp(shadow.Color.A / 255.0 * shadow.Opacity, 0, 1))}\"/>"),
            _ => null,
        };
        if (primitive is null)
        {
            return null;
        }

        var reach = effect is IBlurEffect blurred ? 3 * EffectStyles.Sigma(blurred.Radius) : effect is IDropShadowEffect dropped ? (3 * EffectStyles.Sigma(dropped.BlurRadius)) + Math.Max(Math.Abs(dropped.OffsetX), Math.Abs(dropped.OffsetY)) : 0;
        var area = region.Inflate(reach);
        return $"url(#{Define("vf", $"<filter id=\"\" filterUnits=\"userSpaceOnUse\" x=\"{CssValues.Num(area.X)}\" y=\"{CssValues.Num(area.Y)}\" width=\"{CssValues.Num(area.Width)}\" height=\"{CssValues.Num(area.Height)}\" color-interpolation-filters=\"sRGB\">{primitive}</filter>")})";
    }

    /// <summary>
    /// The reference of an opacity mask over a shape's box in its own space, as Avalonia masks the visual by the brush's
    /// alpha: an SVG mask of alpha (<c>mask-type:alpha</c>) filled with the brush's paint on the box; null for none.
    /// </summary>
    public string? Mask(IBrush? brush, Rect box)
    {
        if (brush is null || box.Width <= 0 || box.Height <= 0 || Paint(brush, box, Matrix.Identity) is not { } paint)
        {
            return null;
        }

        var area = string.Create(CultureInfo.InvariantCulture, $"x=\"{CssValues.Num(box.X)}\" y=\"{CssValues.Num(box.Y)}\" width=\"{CssValues.Num(box.Width)}\" height=\"{CssValues.Num(box.Height)}\"");
        return $"url(#{Define("vm", $"<mask id=\"\" maskUnits=\"userSpaceOnUse\" {area} style=\"mask-type:alpha\"><rect {area} fill=\"{paint}\"/></mask>")})";
    }

    public static bool IsGradient(IBrush? brush) => brush is ILinearGradientBrush or IRadialGradientBrush;

    /// <summary>The id of a <c>&lt;clipPath&gt;</c> of <paramref name="element"/>'s geometry, defined once.</summary>
    public string Clip(ShapeElement element) =>
        Define("vc", $"<clipPath id=\"\"><{element.Tag}{element.Attributes}{(element.EvenOdd ? " clip-rule=\"evenodd\"" : string.Empty)}/></clipPath>");

    private string Reference(string gradient) => $"url(#{Define("vg", gradient)})";

    private string Define(string prefix, string definition)
    {
        var id = prefix + CssValues.Hash(definition);
        if (_written.Add(id))
        {
            _defs.Append(definition.Replace(" id=\"\"", $" id=\"{id}\"", StringComparison.Ordinal));
        }

        return id;
    }

    private string Linear(ILinearGradientBrush brush, Rect target, Matrix toUser)
    {
        var start = brush.StartPoint.ToPixels(target);
        var end = brush.EndPoint.ToPixels(target);
        var transform = Transformed(brush, target, Matrix.Identity) * toUser;
        return $"<linearGradient id=\"\" gradientUnits=\"userSpaceOnUse\" x1=\"{CssValues.Num(start.X)}\" y1=\"{CssValues.Num(start.Y)}\" x2=\"{CssValues.Num(end.X)}\" y2=\"{CssValues.Num(end.Y)}\"{Spread(brush)}{Attribute(transform)}>{Stops(brush)}</linearGradient>";
    }

    private string Radial(IRadialGradientBrush brush, Rect target, Matrix toUser)
    {
        var center = brush.Center.ToPixels(target);
        var origin = brush.GradientOrigin.ToPixels(target);
        var radiusX = brush.RadiusX.ToValue(target.Width);
        var radiusY = brush.RadiusY.ToValue(target.Height);
        var scale = Matrix.Identity;
        if (Math.Abs(radiusX - radiusY) > 1e-9 && radiusX > 0)
        {
            scale = Matrix.CreateTranslation(-center.X, -center.Y) * Matrix.CreateScale(1, radiusY / radiusX) * Matrix.CreateTranslation(center.X, center.Y);
            origin = origin.WithY(((origin.Y - center.Y) * radiusX / radiusY) + center.Y);
        }

        var focus = origin == center ? string.Empty : $" fx=\"{CssValues.Num(origin.X)}\" fy=\"{CssValues.Num(origin.Y)}\"";
        var transform = Transformed(brush, target, scale) * toUser;
        return $"<radialGradient id=\"\" gradientUnits=\"userSpaceOnUse\" cx=\"{CssValues.Num(center.X)}\" cy=\"{CssValues.Num(center.Y)}\" r=\"{CssValues.Num(radiusX)}\"{focus}{Spread(brush)}{Attribute(transform)}>{Stops(brush)}</radialGradient>";
    }

    private static Matrix Transformed(IBrush brush, Rect target, Matrix inner)
    {
        if (brush.Transform is not { } transform)
        {
            return inner;
        }

        var origin = brush.TransformOrigin.ToPixels(target);
        var offset = Matrix.CreateTranslation(origin.X, origin.Y);
        return inner * (-offset * transform.Value * offset);
    }

    /// <summary>
    /// An image brush as a pattern whose tile is the brush's destination on the target, the bitmap in it scaled and aligned
    /// as Avalonia's <c>TileBrushCalculator</c> places it and clipped to the tile; a brush that does not tile has one tile
    /// over its destination, which the target's geometry lies in.
    /// </summary>
    private static string Pattern(IImageBrush brush, Bitmap bitmap, Rect target, Matrix toUser)
    {
        var source = brush.SourceRect.ToPixels(bitmap.Size);
        var destination = brush.DestinationRect.ToPixels(target.Size).Translate(target.Position);
        var (scaleX, scaleY) = Scaling(brush.Stretch, destination.Size, source.Size);
        var (width, height) = (source.Width * scaleX, source.Height * scaleY);
        var left = brush.AlignmentX switch { AlignmentX.Left => 0, AlignmentX.Right => destination.Width - width, _ => (destination.Width - width) / 2 };
        var top = brush.AlignmentY switch { AlignmentY.Top => 0, AlignmentY.Bottom => destination.Height - height, _ => (destination.Height - height) / 2 };
        var transform = Transformed(brush, target, Matrix.Identity) * toUser;
        var opacity = brush.Opacity < 1 ? $" opacity=\"{CssValues.Num(brush.Opacity)}\"" : string.Empty;
        var image = $"<image href=\"{ServedImages.Source(bitmap)}\" x=\"{CssValues.Num(left - (source.X * scaleX))}\" y=\"{CssValues.Num(top - (source.Y * scaleY))}\" width=\"{CssValues.Num(bitmap.Size.Width * scaleX)}\" height=\"{CssValues.Num(bitmap.Size.Height * scaleY)}\" preserveAspectRatio=\"none\"{opacity}/>";
        var (flipX, flipY) = (brush.TileMode is TileMode.FlipX or TileMode.FlipXY, brush.TileMode is TileMode.FlipY or TileMode.FlipXY);
        return $"<pattern id=\"\" patternUnits=\"userSpaceOnUse\" x=\"{CssValues.Num(destination.X)}\" y=\"{CssValues.Num(destination.Y)}\" width=\"{CssValues.Num(destination.Width * (flipX ? 2 : 1))}\" height=\"{CssValues.Num(destination.Height * (flipY ? 2 : 1))}\"{Attribute(transform, "patternTransform")}>"
            + (flipX || flipY ? Mirrored(image, destination.Size, flipX, flipY) : image) + "</pattern>";
    }

    /// <summary>
    /// A flipping tile as Skia's mirror mode draws it: the tile, clipped to its size, then mirrored beside it along each
    /// flipped axis (<c>FlipX</c> every other column, <c>FlipY</c> every other row, <c>FlipXY</c> both), the pattern twice the
    /// tile along those axes.
    /// </summary>
    private static string Mirrored(string image, Size tile, bool flipX, bool flipY)
    {
        var (width, height) = (CssValues.Num(tile.Width), CssValues.Num(tile.Height));
        var clipped = $"<svg width=\"{width}\" height=\"{height}\">{image}</svg>";
        var (right, bottom) = (CssValues.Num(tile.Width * 2), CssValues.Num(tile.Height * 2));
        return clipped
            + (flipX ? $"<g transform=\"matrix(-1 0 0 1 {right} 0)\">{clipped}</g>" : string.Empty)
            + (flipY ? $"<g transform=\"matrix(1 0 0 -1 0 {bottom})\">{clipped}</g>" : string.Empty)
            + (flipX && flipY ? $"<g transform=\"matrix(-1 0 0 -1 {right} {bottom})\">{clipped}</g>" : string.Empty);
    }

    private static (double X, double Y) Scaling(Stretch stretch, Size destination, Size source)
    {
        var (x, y) = (source.Width > 0 ? destination.Width / source.Width : 1, source.Height > 0 ? destination.Height / source.Height : 1);
        return stretch switch
        {
            Stretch.Fill => (x, y),
            Stretch.Uniform => (Math.Min(x, y), Math.Min(x, y)),
            Stretch.UniformToFill => (Math.Max(x, y), Math.Max(x, y)),
            _ => (1, 1),
        };
    }

    private static string Attribute(Matrix matrix, string name = "gradientTransform") => matrix.IsIdentity
        ? string.Empty
        : string.Create(CultureInfo.InvariantCulture, $" {name}=\"matrix({CssValues.Num(matrix.M11)} {CssValues.Num(matrix.M12)} {CssValues.Num(matrix.M21)} {CssValues.Num(matrix.M22)} {CssValues.Num(matrix.M31)} {CssValues.Num(matrix.M32)})\"");

    private static string Spread(IGradientBrush brush) => brush.SpreadMethod switch
    {
        GradientSpreadMethod.Reflect => " spreadMethod=\"reflect\"",
        GradientSpreadMethod.Repeat => " spreadMethod=\"repeat\"",
        _ => string.Empty,
    };

    private string Stops(IGradientBrush brush)
    {
        var stops = new StringBuilder();
        foreach (var stop in brush.GradientStops)
        {
            if (Follows && brush.Opacity >= 1 && stop is GradientStop bound && Plans.LocalBindings.IsBound(bound, GradientStop.ColorProperty))
            {
                stops.Append(CultureInfo.InvariantCulture, $"<stop offset=\"{CssValues.Num(Math.Clamp(stop.Offset, 0, 1))}\" stop-color=\"{Slot(bound, GradientStop.ColorProperty, Plans.ValueFormat.Color)}\"/>");
                continue;
            }

            var alpha = stop.Color.A / 255.0 * brush.Opacity;
            stops.Append(CultureInfo.InvariantCulture, $"<stop offset=\"{CssValues.Num(Math.Clamp(stop.Offset, 0, 1))}\" stop-color=\"{CssValues.Color(Color.FromRgb(stop.Color.R, stop.Color.G, stop.Color.B))}\"");
            stops.Append(alpha < 1 ? string.Create(CultureInfo.InvariantCulture, $" stop-opacity=\"{CssValues.Num(alpha)}\"") : string.Empty);
            stops.Append("/>");
        }

        return stops.ToString();
    }
}
