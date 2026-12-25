using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// A visual brush (a scope's tiled grid, a waveform that scrolls) as the image brush Avalonia's tile brush draws it as:
/// its visual laid out at its own size and rendered by Avalonia into a bitmap, placed, tiled, stretched, aligned and faded
/// as the brush places it (<see cref="ImageFills"/>), so the web shows what the desktop paints.
/// </summary>
internal static class VisualFills
{
    public static ImageBrush? Image(VisualBrush brush)
    {
        if (brush.Visual is not Control visual)
        {
            return null;
        }

        visual.Measure(Size.Infinity);
        visual.Arrange(new Rect(visual.DesiredSize));
        var size = visual.Bounds.Size;
        if (size.Width < 1 || size.Height < 1)
        {
            return null;
        }

        var bitmap = new RenderTargetBitmap(PixelSize.FromSize(size, 1));
        bitmap.Render(visual);
        return new ImageBrush(bitmap)
        {
            TileMode = brush.TileMode,
            DestinationRect = brush.DestinationRect,
            SourceRect = brush.SourceRect,
            Stretch = brush.Stretch,
            AlignmentX = brush.AlignmentX,
            AlignmentY = brush.AlignmentY,
            Opacity = brush.Opacity,
            Transform = brush.Transform,
            TransformOrigin = brush.TransformOrigin,
        };
    }
}
