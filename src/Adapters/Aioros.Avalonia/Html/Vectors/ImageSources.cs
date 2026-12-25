using System.Globalization;
using Aioros.Avalonia.Hosting;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Aioros.Avalonia.Html.Vectors;

/// <summary>
/// What an <c>&lt;img&gt;</c> shows of an image an <c>Image</c> draws that is not a bitmap: a <see cref="DrawingImage"/>,
/// vector, as the SVG of its drawing at its size (an inline data URI, as a <c>Path</c> is inline SVG); a
/// <see cref="CroppedBitmap"/> of a bitmap as its source's address cropped to its source rectangle
/// (<see cref="ImageVariant.Crop"/>); and any other image, or a drawing SVG would not reproduce, as Avalonia draws it,
/// a PNG at twice its size. Each keeps the image's size, which the element's width and height take.
/// </summary>
internal static class ImageSources
{
    public static (string Source, Size Size)? Of(IImage? image) => image switch
    {
        null => null,
        Bitmap bitmap => (ServedImages.Source(bitmap), bitmap.Size),
        CroppedBitmap { Source: Bitmap source } cropped => (ServedImages.Source(source, ImageVariant.Cropped(cropped.SourceRect, source.PixelSize)), cropped.Size),
        DrawingImage { Drawing: { } drawing } vector when Svg(drawing, vector.Size) is { } svg => (DrawingSvg.Data(svg), vector.Size),
        _ => Raster(image),
    };

    private static string? Svg(Drawing drawing, Size size)
    {
        var bounds = drawing.GetBounds();
        var parts = DrawingSvg.Drawn(drawing, Matrix.CreateTranslation(-bounds.X, -bounds.Y));
        return parts is null ? null : string.Create(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{Looks.CssValues.Num(size.Width)}\" height=\"{Looks.CssValues.Num(size.Height)}\" viewBox=\"0 0 {Looks.CssValues.Num(size.Width)} {Looks.CssValues.Num(size.Height)}\">{parts}</svg>");
    }

    private static (string Source, Size Size)? Raster(IImage image)
    {
        var size = image.Size;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return null;
        }

        using var bitmap = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(size.Width * 2), (int)Math.Ceiling(size.Height * 2)), new Vector(192, 192));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.DrawImage(image, new Rect(size));
        }

        return ("data:image/png;base64," + Drawings.Encode(bitmap).Base64, size);
    }
}
