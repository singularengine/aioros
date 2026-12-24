using Aioros.Avalonia.Hosting;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// An image brush as a CSS background layer placed as Avalonia's tile brush places it (<c>TileBrushCalculator</c>): with
/// its whole box as the destination, the bitmap scaled by its <c>Stretch</c> (<c>Fill</c> to <c>100% 100%</c>,
/// <c>Uniform</c> to <c>contain</c>, <c>UniformToFill</c> to <c>cover</c>, <c>None</c> to its own size) and aligned by
/// <c>AlignmentX</c> and <c>AlignmentY</c> as percentages, which CSS resolves against the room left as Avalonia's
/// alignment does; another destination is the tile the bitmap is stretched to, repeated when <c>TileMode</c> tiles. The
/// bitmap is read from the address its file is served at, or from a data URI (<see cref="ServedImages"/>).
/// </summary>
internal static class ImageFills
{
    public static string? Of(IBrush? brush) => brush is IImageBrush { Source: Bitmap bitmap } image ? Url(bitmap) + Placement(image, bitmap.Size) : null;

    /// <summary>The bitmap of a bound source as a CSS image, or <c>none</c> for anything else.</summary>
    public static string Url(object? source) => source is Bitmap bitmap ? $"url({ServedImages.Source(bitmap)})" : "none";

    /// <summary>The layer's position, size and repeat, written after its image; an unstretched bitmap of unknown size takes its own.</summary>
    public static string Placement(ITileBrush brush, Size image = default)
    {
        var whole = brush.DestinationRect == RelativeRect.Fill;
        var destination = brush.DestinationRect;
        var position = whole
            ? $"{Percent(brush.AlignmentX switch { AlignmentX.Left => 0, AlignmentX.Right => 1, _ => 0.5 })} {Percent(brush.AlignmentY switch { AlignmentY.Top => 0, AlignmentY.Bottom => 1, _ => 0.5 })}"
            : $"{Length(destination.Rect.X, destination.Unit)} {Length(destination.Rect.Y, destination.Unit)}";
        var size = !whole ? $"{Length(destination.Rect.Width, destination.Unit)} {Length(destination.Rect.Height, destination.Unit)}"
            : brush.Stretch switch
            {
                Stretch.Fill => "100% 100%",
                Stretch.Uniform => "contain",
                Stretch.UniformToFill => "cover",
                _ when image.Width > 0 && image.Height > 0 => $"{CssValues.Px(image.Width)} {CssValues.Px(image.Height)}",
                _ => "auto",
            };
        return $" {position}/{size} {(brush.TileMode == TileMode.None ? "no-repeat" : "repeat")}";
    }

    private static string Percent(double share) => CssValues.Num(share * 100) + "%";

    private static string Length(double value, RelativeUnit unit) => unit == RelativeUnit.Relative ? Percent(value) : CssValues.Px(value);
}
