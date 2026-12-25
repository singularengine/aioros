using System.Globalization;
using Aioros.Avalonia.Hosting;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// An image brush as a CSS background layer placed as Avalonia's tile brush places it (<c>TileBrushCalculator</c>): with
/// its whole box as the destination, the bitmap scaled by its <c>Stretch</c> (<c>Fill</c> to <c>100% 100%</c>,
/// <c>Uniform</c> to <c>contain</c>, <c>UniformToFill</c> to <c>cover</c>, <c>None</c> to its own size) and aligned by
/// <c>AlignmentX</c> and <c>AlignmentY</c> as percentages, which CSS resolves against the room left as Avalonia's
/// alignment does; another destination is the tile, the bitmap drawn into it as the brush stretches and aligns it
/// (<see cref="ImageTile"/>), at the destination when it does not tile and repeated from its mirror point when it does, as
/// Skia's shader places Avalonia's tile at minus the destination's offset. The bitmap is read from the address its file is
/// served at, or from a data URI (<see cref="ServedImages"/>), as the brush's variant (<see cref="ImageVariant"/>): faded by
/// its <c>Opacity</c>, which CSS cannot apply to one layer, and for a flipping tile the tile beside its mirror, repeated over
/// twice the tile along each flipped axis. A brush that shows a part of its bitmap (<c>SourceRect</c>) in a box of known
/// size is a tile too, its whole box when its destination is, since CSS cannot cut a background image.
/// </summary>
internal static class ImageFills
{
    /// <summary>The brush's layer over a box of this size, when it is an image brush with a bitmap.</summary>
    public static string? Of(IBrush? brush, Size box = default) => brush switch
    {
        IImageBrush { Source: Bitmap bitmap } image => Url(bitmap, ImageVariant.Of(image, bitmap.PixelSize.ToSize(1), box)) + Placement(image, bitmap.Size, box),
        VisualBrush visual when VisualFills.Image(visual) is { } image => Of(image, box),
        _ => null,
    };

    /// <summary>The bitmap of a bound source as a CSS image in the variant its address query names, or <c>none</c> for anything else.</summary>
    public static ValueFormatter Formatter(string? query)
    {
        var variant = ImageVariant.FromQuery(query);
        return source => Url(source, variant);
    }

    /// <summary>
    /// The mark of a box whose image brush needs a drawn tile its size alone gives (<c>data-aioros-tile</c>): a part of the
    /// bitmap (<c>SourceRect</c>), or a stretched bitmap in a relative destination, in a box without a length of its own.
    /// The tile module measures the box and asks for the tile of its destination, as the server does for a box of known
    /// size: the mark names the destination, whether it tiles, the variant's opacity and flips, and the tile's stretch,
    /// alignment and source.
    /// </summary>
    public static string Attributes(Control control)
    {
        var brush = control switch { Border border => border.Background, Panel panel => panel.Background, _ => null };
        if (brush is not ImageBrush image || BoxStyles.Sized(control) != default)
        {
            return string.Empty;
        }

        var destination = image.DestinationRect;
        var cut = ImageTile.Cuts(image);
        if (destination.Unit == RelativeUnit.Absolute || (!cut && (destination == RelativeRect.Fill || image.Stretch == Stretch.Fill)))
        {
            return string.Empty;
        }

        var tile = new ImageTile(1, 1, image.Stretch, image.AlignmentX, image.AlignmentY, cut ? image.SourceRect : RelativeRect.Fill).Query["t=1x1&".Length..];
        var variant = (ImageVariant.Of(image) with { Tile = null }).Query.TrimStart('?');
        var rect = destination.Rect;
        var mark = string.Create(CultureInfo.InvariantCulture,
            $"r{rect.X:0.####},{rect.Y:0.####},{rect.Width:0.####},{rect.Height:0.####} {(image.TileMode == TileMode.None ? 0 : 1)} {(variant.Length == 0 ? "-" : variant)} {tile}");
        return $" data-aioros-tile=\"{CssValues.Encode(mark)}\"";
    }

    private static string Url(object? source, ImageVariant variant) => source is Bitmap bitmap ? $"url({ServedImages.Source(bitmap, variant)})" : "none";

    /// <summary>
    /// The layer's position, size and repeat, written after its image; an unstretched bitmap of unknown size takes its own,
    /// and a relative destination in a box of unknown size its share of the box.
    /// </summary>
    public static string Placement(ITileBrush brush, Size image = default, Size box = default)
    {
        var whole = brush.DestinationRect == RelativeRect.Fill && !(ImageTile.Cuts(brush) && box.Width > 0 && box.Height > 0);
        var destination = brush.DestinationRect;
        var variant = ImageVariant.Of(brush);
        var repeat = brush.TileMode == TileMode.None ? "no-repeat" : "repeat";
        if (whole)
        {
            return $" {Aligned(brush)}/{Whole(brush.Stretch, image)} {repeat}";
        }

        if (destination.Unit == RelativeUnit.Relative && (box.Width <= 0 || box.Height <= 0))
        {
            return $" {Percent(destination.Rect.X)} {Percent(destination.Rect.Y)}/{Percent(Doubled(destination.Rect.Width, variant.FlipX))} {Percent(Doubled(destination.Rect.Height, variant.FlipY))} {repeat}";
        }

        var tile = destination.ToPixels(box);
        var origin = brush.TileMode == TileMode.None ? tile.Position : -tile.Position;
        return $" {CssValues.Px(origin.X)} {CssValues.Px(origin.Y)}/{CssValues.Px(Doubled(tile.Width, variant.FlipX))} {CssValues.Px(Doubled(tile.Height, variant.FlipY))} {repeat}";
    }

    private static string Aligned(ITileBrush brush) =>
        $"{Percent(brush.AlignmentX switch { AlignmentX.Left => 0, AlignmentX.Right => 1, _ => 0.5 })} {Percent(brush.AlignmentY switch { AlignmentY.Top => 0, AlignmentY.Bottom => 1, _ => 0.5 })}";

    private static double Doubled(double length, bool flipped) => flipped ? length * 2 : length;

    private static string Whole(Stretch stretch, Size image) => stretch switch
    {
        Stretch.Fill => "100% 100%",
        Stretch.Uniform => "contain",
        Stretch.UniformToFill => "cover",
        _ when image.Width > 0 && image.Height > 0 => $"{CssValues.Px(image.Width)} {CssValues.Px(image.Height)}",
        _ => "auto",
    };

    private static string Percent(double share) => CssValues.Num(share * 100) + "%";
}
