using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// What an image brush does to its bitmap that CSS cannot do to a background layer: its <c>Opacity</c>, which Avalonia
/// draws the bitmap with, and a flipping <c>TileMode</c>, whose tiles Skia mirrors every other column (<c>FlipX</c>), row
/// (<c>FlipY</c>) or both (<c>FlipXY</c>). The variant is the bitmap with the opacity applied to its premultiplied pixels,
/// and for a flip the tile CSS and SVG repeat as they are: the bitmap and its mirror side by side, the tile twice the size
/// along each flipped axis, drawn first into the brush's tile when it does not fill its destination or shows a part of the bitmap (<see cref="ImageTile"/>).
/// A served image carries it as the query of its address (<c>?o=0.5&amp;f=x&amp;t=20x10&amp;s=u&amp;a=cc&amp;r=r0,0,0.5,1</c>), written in
/// one canonical form so that each variant has one address. A <see cref="CroppedBitmap"/> is its source's variant cropped to its
/// source rectangle in pixels before anything else (<c>?c=40,0,120,90</c>).
/// </summary>
internal sealed record ImageVariant(double Opacity, bool FlipX, bool FlipY, ImageTile? Tile = null, PixelRect? Crop = null)
{
    public static ImageVariant None { get; } = new(1, false, false);

    public bool IsNone => Opacity >= 1 && !FlipX && !FlipY && Tile is null && Crop is null;

    /// <summary>The variant a cropped bitmap shows of its source: the source rectangle, the whole bitmap for an empty one, within the bitmap.</summary>
    public static ImageVariant Cropped(PixelRect rectangle, PixelSize bitmap)
    {
        var whole = new PixelRect(bitmap);
        var crop = rectangle.Width <= 0 || rectangle.Height <= 0 ? whole : rectangle.Intersect(whole);
        return crop == whole ? None : None with { Crop = crop };
    }

    /// <summary>
    /// The variant an image brush draws its bitmap with: its opacity, its flips when it tiles, and its tile when the bitmap,
    /// of this pixel size when it is known (Avalonia's tile brush measures a bitmap by its pixels), does not fill its
    /// destination in a box of this size.
    /// </summary>
    public static ImageVariant Of(ITileBrush brush, Size image = default, Size box = default)
    {
        ArgumentNullException.ThrowIfNull(brush);
        var tiled = brush.DestinationRect != RelativeRect.Fill;
        return new(Math.Clamp(Math.Round(brush.Opacity, 3), 0, 1), tiled && brush.TileMode is TileMode.FlipX or TileMode.FlipXY, tiled && brush.TileMode is TileMode.FlipY or TileMode.FlipXY, ImageTile.Of(brush, image, box));
    }

    /// <summary>The variant an address query names (<see cref="Query"/>), the bitmap as it is for none.</summary>
    public static ImageVariant FromQuery(string? query) => Parse(query) ?? None;

    /// <summary>The query of the variant's address, empty for the bitmap as it is.</summary>
    public string Query => IsNone ? string.Empty
        : "?" + string.Join('&', new[] { Crop is { } crop ? string.Create(CultureInfo.InvariantCulture, $"c={crop.X},{crop.Y},{crop.Width},{crop.Height}") : null, Opacity < 1 ? "o=" + Opacity.ToString("0.###", CultureInfo.InvariantCulture) : null, Flip is { } flip ? "f=" + flip : null, Tile?.Query }.OfType<string>());

    private string? Flip => (FlipX, FlipY) switch
    {
        (true, true) => "xy",
        (true, false) => "x",
        (false, true) => "y",
        _ => null,
    };

    /// <summary>The variant an address query names (<c>?o=0.5&amp;f=x</c>), or null for a query that is not one variant's canonical form.</summary>
    public static ImageVariant? Parse(string? query)
    {
        if (Values(query) is not { } values)
        {
            return null;
        }

        var (opacity, flip) = (values.GetValueOrDefault("o"), values.GetValueOrDefault("f"));
        var tiled = values.ContainsKey("t") || values.ContainsKey("s") || values.ContainsKey("a") || values.ContainsKey("r");
        var tile = tiled ? ImageTile.Parse(values.GetValueOrDefault("t"), values.GetValueOrDefault("s"), values.GetValueOrDefault("a"), values.GetValueOrDefault("r")) : null;
        var crop = values.TryGetValue("c", out var cropped) ? Rectangle(cropped) : null;
        if (Faded(opacity) is not { } faded || flip is not (null or "x" or "y" or "xy") || (tiled && tile is null) || (cropped is not null && crop is null))
        {
            return null;
        }

        var variant = new ImageVariant(faded, flip is "x" or "xy", flip is "y" or "xy", tile, crop);
        return variant.Query == (query ?? string.Empty) ? variant : null;
    }

    /// <summary>A query's values by name, or null when it names anything but a variant's values or one of them twice.</summary>
    private static Dictionary<string, string>? Values(string? query)
    {
        var parts = (query ?? string.Empty).TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Select(static part => part.Split('=', 2)).ToList();
        return parts.Exists(static part => part.Length != 2 || part[0] is not ("c" or "o" or "f" or "t" or "s" or "a" or "r")) || parts.DistinctBy(static part => part[0]).Count() != parts.Count
            ? null
            : parts.ToDictionary(static part => part[0], static part => part[1], StringComparer.Ordinal);
    }

    /// <summary>The rectangle a query's crop names (<c>40,0,120,90</c>), or null for one that is not four integers with a size.</summary>
    private static PixelRect? Rectangle(string text) =>
        text.Split(',') is [var x, var y, var width, var height]
        && int.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out var left) && int.TryParse(y, NumberStyles.None, CultureInfo.InvariantCulture, out var top)
        && int.TryParse(width, NumberStyles.None, CultureInfo.InvariantCulture, out var wide) && int.TryParse(height, NumberStyles.None, CultureInfo.InvariantCulture, out var high) && wide > 0 && high > 0
            ? new PixelRect(left, top, wide, high)
            : null;

    /// <summary>The opacity a query's value names, 1 for none, or null for a value that is not one below 1.</summary>
    private static double? Faded(string? opacity) =>
        opacity is null ? 1
        : double.TryParse(opacity, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) && value is >= 0 and < 1 ? value
        : null;

    /// <summary>The bitmap as the variant draws it: its premultiplied pixels drawn into its tile, faded by the opacity, mirrored into the flipped tile.</summary>
    public Bitmap Apply(Bitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var (pixels, width, height) = Transform(Pixels(bitmap), bitmap.PixelSize.Width, bitmap.PixelSize.Height);
        var result = new WriteableBitmap(new PixelSize(width, height), bitmap.Dpi, PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var buffer = result.Lock();
        for (var y = 0; y < height; y++)
        {
            Marshal.Copy(pixels, y * width * 4, buffer.Address + (y * buffer.RowBytes), width * 4);
        }

        return result;
    }

    /// <summary>
    /// The variant of an image file's bytes, encoded as PNG, decoded and encoded by Skia, which Avalonia decodes the file
    /// with, so the web host serves it before Avalonia has started.
    /// </summary>
    public byte[] Apply(byte[] file)
    {
        using var decoded = SKBitmap.Decode(file) ?? throw new InvalidDataException("The image file cannot be decoded.");
        using var source = new SKBitmap(new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(source))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.DrawBitmap(decoded, 0, 0);
        }

        var (pixels, width, height) = Transform(source.Bytes, decoded.Width, decoded.Height);
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var image = SKImage.FromPixels(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul), handle.AddrOfPinnedObject(), width * 4);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return data.ToArray();
        }
        finally
        {
            handle.Free();
        }
    }

    private (byte[] Pixels, int Width, int Height) Transform(byte[] pixels, int width, int height)
    {
        (byte[] Pixels, int Width, int Height) cropped = Crop is { } crop ? Cut(pixels, width, height, crop) : (pixels, width, height);
        return Tile is { } tile ? Mirrored(tile.Draw(cropped.Pixels, cropped.Width, cropped.Height)) : Mirrored(cropped);
    }

    /// <summary>The pixels of the rectangle, the part of it outside the bitmap transparent.</summary>
    private static (byte[] Pixels, int Width, int Height) Cut(byte[] pixels, int width, int height, PixelRect crop)
    {
        var target = new byte[crop.Width * crop.Height * 4];
        for (var y = 0; y < crop.Height; y++)
        {
            var row = crop.Y + y;
            var from = Math.Max(0, crop.X);
            var to = Math.Min(width, crop.X + crop.Width);
            if (row >= 0 && row < height && to > from)
            {
                Buffer.BlockCopy(pixels, ((row * width) + from) * 4, target, ((y * crop.Width) + (from - crop.X)) * 4, (to - from) * 4);
            }
        }

        return (target, crop.Width, crop.Height);
    }

    private (byte[] Pixels, int Width, int Height) Mirrored((byte[] Pixels, int Width, int Height) drawn)
    {
        var (source, sourceWidth, sourceHeight) = drawn;
        var (width, height) = (sourceWidth * (FlipX ? 2 : 1), sourceHeight * (FlipY ? 2 : 1));
        var target = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            var row = y < sourceHeight ? y : (2 * sourceHeight) - 1 - y;
            for (var x = 0; x < width; x++)
            {
                var column = x < sourceWidth ? x : (2 * sourceWidth) - 1 - x;
                var from = ((row * sourceWidth) + column) * 4;
                var to = ((y * width) + x) * 4;
                for (var channel = 0; channel < 4; channel++)
                {
                    target[to + channel] = (byte)Math.Round(source[from + channel] * Opacity);
                }
            }
        }

        return (target, width, height);
    }

    private static byte[] Pixels(Bitmap bitmap)
    {
        var size = bitmap.PixelSize;
        using var copy = new WriteableBitmap(size, bitmap.Dpi, PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var buffer = copy.Lock();
        bitmap.CopyPixels(buffer);
        var pixels = new byte[size.Width * size.Height * 4];
        for (var y = 0; y < size.Height; y++)
        {
            Marshal.Copy(buffer.Address + (y * buffer.RowBytes), pixels, y * size.Width * 4, size.Width * 4);
        }

        return pixels;
    }
}
