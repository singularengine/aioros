using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using SkiaSharp;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The tile an image brush draws into a destination that is not its whole box when the bitmap does not fill it, or into
/// any destination when it shows a part of the bitmap (<c>SourceRect</c>), as Avalonia's <c>TileBrushCalculator</c> draws
/// it: the destination's size, the bitmap moved by minus the source's corner and scaled by its <c>Stretch</c> from the
/// source's size (<c>None</c> its own size, <c>Fill</c> to the destination, <c>Uniform</c> to fit, <c>UniformToFill</c>
/// to cover), aligned by <c>AlignmentX</c> and <c>AlignmentY</c> over the room left, cut to the tile only, so the bitmap
/// around the source shows where the source leaves room, transparent beyond it. CSS sizes a background layer to the box,
/// never to a tile inside it nor to a part of its image, so the tile is served drawn; its query
/// (<c>t=20x10&amp;s=u&amp;a=cc&amp;r=r0.5,0,0.5,1</c>) names the destination in device-independent pixels, the stretch,
/// the alignment and the source, relative to the bitmap's size (<c>r</c>) or in its pixels (<c>a</c>), and the bitmap is
/// read from the served file, so a bound source's tile follows its own size.
/// </summary>
internal sealed record ImageTile(double Width, double Height, Stretch Stretch, AlignmentX AlignmentX, AlignmentY AlignmentY, RelativeRect Source)
{
    /// <summary>The longest side of a destination, in device-independent pixels.</summary>
    public const int Longest = 4096;

    /// <summary>The longest side of a drawn tile, in pixels.</summary>
    private const int Drawn = 2048;

    /// <summary>
    /// The tile of a brush whose destination is not its whole box and whose bitmap, of this size when it is known, does not
    /// fill it; nothing for a relative destination in a box of unknown size.
    /// </summary>
    public static ImageTile? Of(ITileBrush brush, Size image, Size box)
    {
        ArgumentNullException.ThrowIfNull(brush);
        var destination = brush.DestinationRect;
        var cut = Cuts(brush);
        if ((!cut && (destination == RelativeRect.Fill || brush.Stretch == Stretch.Fill)) || (destination.Unit == RelativeUnit.Relative && (box.Width <= 0 || box.Height <= 0)))
        {
            return null;
        }

        var size = destination.ToPixels(box).Size;
        var tile = new ImageTile(Math.Round(size.Width, 2), Math.Round(size.Height, 2), brush.Stretch, brush.AlignmentX, brush.AlignmentY, cut ? brush.SourceRect : RelativeRect.Fill);
        return tile.Width is <= 0 or > Longest || tile.Height is <= 0 or > Longest || (!cut && image.Width > 0 && image.Height > 0 && tile.Filled(image.Width, image.Height)) ? null : tile;
    }

    /// <summary>Whether a brush shows a part of its bitmap: a source other than the whole bitmap.</summary>
    public static bool Cuts(ITileBrush brush)
    {
        ArgumentNullException.ThrowIfNull(brush);
        var source = brush.SourceRect;
        return source != RelativeRect.Fill && !(source.Unit == RelativeUnit.Relative && source.Rect == new Rect(0, 0, 1, 1));
    }

    /// <summary>The tile's part of an address query.</summary>
    public string Query => string.Create(CultureInfo.InvariantCulture, $"t={Width:0.##}x{Height:0.##}&s={StretchLetter}&a={AlignmentLetters}") + (Source == RelativeRect.Fill ? string.Empty : "&r=" + SourceText);

    /// <summary>The tile its query's values name, or null for values that do not name one.</summary>
    public static ImageTile? Parse(string? size, string? stretch, string? alignment, string? source)
    {
        if (size?.Split('x') is not [var width, var height] || !Length(width, out var across) || !Length(height, out var down)
            || stretch is not ("n" or "u" or "c" or "f") || alignment is not [var x and ('l' or 'c' or 'r'), var y and ('t' or 'c' or 'b')]
            || Region(source) is not { } region || (stretch == "f" && source is null))
        {
            return null;
        }

        return new(across, down, stretch switch { "n" => Stretch.None, "u" => Stretch.Uniform, "f" => Stretch.Fill, _ => Stretch.UniformToFill },
            x switch { 'l' => AlignmentX.Left, 'r' => AlignmentX.Right, _ => AlignmentX.Center },
            y switch { 't' => AlignmentY.Top, 'b' => AlignmentY.Bottom, _ => AlignmentY.Center }, region);
    }

    /// <summary>The source a query's value names (<c>r0.5,0,0.5,1</c>, <c>a10,0,20,20</c>), the whole bitmap for none, or null for a value that names none.</summary>
    private static RelativeRect? Region(string? source)
    {
        if (source is null)
        {
            return RelativeRect.Fill;
        }

        var unit = source.Length > 0 ? source[0] switch { 'r' => RelativeUnit.Relative, 'a' => RelativeUnit.Absolute, _ => (RelativeUnit?)null } : null;
        var values = source.Length > 1 ? source[1..].Split(',') : [];
        var parsed = values.Select(static value => double.TryParse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : double.NaN).ToArray();
        return unit is { } known && parsed is [var x, var y, > 0 and var width, > 0 and var height] && double.IsFinite(x) && double.IsFinite(y) && width <= Longest && height <= Longest
            ? new RelativeRect(x, y, width, height, known)
            : null;
    }

    private string SourceText => string.Create(CultureInfo.InvariantCulture,
        $"{(Source.Unit == RelativeUnit.Relative ? 'r' : 'a')}{Source.Rect.X:0.####},{Source.Rect.Y:0.####},{Source.Rect.Width:0.####},{Source.Rect.Height:0.####}");

    /// <summary>The bitmap's premultiplied BGRA pixels drawn into the tile, at the scale that keeps the bitmap's own pixels.</summary>
    public (byte[] Pixels, int Width, int Height) Draw(byte[] pixels, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        var part = Source.ToPixels(new Size(width, height));
        var (scaleX, scaleY) = Scales(part.Width, part.Height);
        var density = Math.Min(Math.Max(1, 1 / Math.Min(scaleX, scaleY)), Drawn / Math.Max(Width, Height));
        var (across, down) = ((int)Math.Ceiling((Width * density) - 0.001), (int)Math.Ceiling((Height * density) - 0.001));
        var x = Offset(AlignmentX switch { AlignmentX.Left => 0, AlignmentX.Right => 1, _ => 0.5 }, Width, part.Width * scaleX) - (part.X * scaleX);
        var y = Offset(AlignmentY switch { AlignmentY.Top => 0, AlignmentY.Bottom => 1, _ => 0.5 }, Height, part.Height * scaleY) - (part.Y * scaleY);
        using var target = new SKBitmap(new SKImageInfo(across, down, SKColorType.Bgra8888, SKAlphaType.Premul));
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var source = SKImage.FromPixels(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul), handle.AddrOfPinnedObject(), width * 4);
            using var canvas = new SKCanvas(target);
            canvas.Clear(SKColors.Transparent);
            canvas.Scale((float)(across / Width), (float)(down / Height));
            canvas.Translate((float)x, (float)y);
            canvas.Scale((float)scaleX, (float)scaleY);
            canvas.DrawImage(source, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
        finally
        {
            handle.Free();
        }

        return (target.Bytes, across, down);
    }

    private bool Filled(double width, double height) =>
        Scales(width, height) is var (x, y) && Math.Abs((width * x) - Width) < 0.01 && Math.Abs((height * y) - Height) < 0.01;

    private (double X, double Y) Scales(double width, double height) => Stretch switch
    {
        Stretch.Uniform => (Math.Min(Width / width, Height / height), Math.Min(Width / width, Height / height)),
        Stretch.UniformToFill => (Math.Max(Width / width, Height / height), Math.Max(Width / width, Height / height)),
        Stretch.Fill => (Width / width, Height / height),
        _ => (1, 1),
    };

    private static double Offset(double share, double room, double drawn) => share * (room - drawn);

    private string StretchLetter => Stretch switch { Stretch.None => "n", Stretch.Uniform => "u", Stretch.Fill => "f", _ => "c" };

    private string AlignmentLetters =>
        string.Concat(AlignmentX switch { AlignmentX.Left => "l", AlignmentX.Right => "r", _ => "c" }, AlignmentY switch { AlignmentY.Top => "t", AlignmentY.Bottom => "b", _ => "c" });

    private static bool Length(string text, out double value) =>
        double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value is > 0 and <= Longest;
}
