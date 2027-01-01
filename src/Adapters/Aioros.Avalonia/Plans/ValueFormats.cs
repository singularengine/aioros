using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Plans;

internal static class ValueFormats
{
    public static ValueFormatter? For(ValueFormat format) => Of(format).Formatter;

    /// <summary>The format of a value; the argument says what the format needs besides it (an image's variant).</summary>
    public static Format Of(ValueFormat format, string? argument = null) => format switch
    {
        ValueFormat.CssNumber => Slots.FormatOf("css-number"),
        ValueFormat.Points => Slots.FormatOf("points"),
        ValueFormat.Color => Slots.FormatOf("color", argument),
        ValueFormat.Icon => Slots.FormatOf("icon"),
        ValueFormat.Thickness => Slots.FormatOf("thickness"),
        ValueFormat.InlineThickness => Slots.FormatOf("inline-thickness"),
        ValueFormat.TurnedInlineThickness => Slots.FormatOf("turned-inline-thickness"),
        ValueFormat.OverlapSide => Slots.FormatOf("overlap-side", argument),
        ValueFormat.Shadow => Slots.FormatOf("shadow"),
        ValueFormat.CornerRadius => Slots.FormatOf("corner-radius"),
        ValueFormat.Tangent => Slots.FormatOf("tangent"),
        ValueFormat.Matrix => Slots.FormatOf("matrix"),
        ValueFormat.Transform => Slots.FormatOf("transform"),
        ValueFormat.HexColor => Slots.FormatOf("hex-color"),
        ValueFormat.Href => Slots.FormatOf("href"),
        ValueFormat.Track => Slots.FormatOf("track"),
        ValueFormat.Image => Slots.FormatOf("image", argument),
        ValueFormat.ImageSource => Slots.FormatOf("image-source"),
        ValueFormat.ImageWidth => Slots.FormatOf("image-width"),
        ValueFormat.ImageHeight => Slots.FormatOf("image-height"),
        ValueFormat.ShapeWidth => Slots.FormatOf("shape-width", argument),
        ValueFormat.ShapeHeight => Slots.FormatOf("shape-height", argument),
        ValueFormat.ShapeView => Slots.FormatOf("shape-view", argument),
        ValueFormat.ShapeData => Slots.FormatOf("shape-data", argument),
        ValueFormat.ShapeRule => Slots.FormatOf("shape-rule", argument),
        ValueFormat.Parameter => Slots.FormatOf("parameter"),
        ValueFormat.SvgPaint => Slots.FormatOf("svg-paint", argument),
        ValueFormat.SvgPaintDefs => Slots.FormatOf("svg-paint-defs", argument),
        ValueFormat.Offset => Slots.FormatOf("offset-vector"),
        ValueFormat.BlurSigma => Slots.FormatOf("blur-sigma"),
        ValueFormat.ClipPath => Slots.FormatOf("clip-path"),
        ValueFormat.ArcElement => Slots.FormatOf("arc-element", argument),
        ValueFormat.ArcDefinitions => Slots.FormatOf("arc-definitions", argument),
        ValueFormat.LayoutBox => Slots.FormatOf("layout-box", argument),
        ValueFormat.LayoutPlacement => Slots.FormatOf("layout-placement", argument),
        ValueFormat.SpannedGradient => Slots.FormatOf("spanned-gradient", argument),
        ValueFormat.SpannedGradientId => Slots.FormatOf("spanned-gradient-id", argument),
        _ => Format.Text,
    };

    public static string Apply(ValueFormat format, object? value, string? argument = null) => Of(format, argument).Apply(value);
}
