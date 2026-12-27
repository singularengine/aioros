namespace Aioros.Avalonia.Tests.Controls;

internal static class Pixels
{
    public static int Red(byte[] png)
    {
        var (bytes, _, bgra) = Decode(png);
        var red = 0;
        for (var index = 0; index < bytes.Length; index += 4)
        {
            var (r, g, b) = bgra ? (bytes[index + 2], bytes[index + 1], bytes[index]) : (bytes[index], bytes[index + 1], bytes[index + 2]);
            if (r > 200 && g < 80 && b < 80)
            {
                red++;
            }
        }

        return red;
    }

    public static (byte R, byte G, byte B) At(byte[] png, int x, int y)
    {
        var (bytes, width, bgra) = Decode(png);
        var index = ((y * width) + x) * 4;
        return bgra ? (bytes[index + 2], bytes[index + 1], bytes[index]) : (bytes[index], bytes[index + 1], bytes[index + 2]);
    }

    /// <summary>How many pixels of a region are darker than mid grey, the ink of a text drawn there.</summary>
    public static int Dark(byte[] png, int left, int top, int width, int height)
    {
        var (bytes, stride, bgra) = Decode(png);
        var dark = 0;
        for (var y = top; y < top + height; y++)
        {
            for (var x = left; x < left + width; x++)
            {
                var index = ((y * stride) + x) * 4;
                var (r, g, b) = bgra ? (bytes[index + 2], bytes[index + 1], bytes[index]) : (bytes[index], bytes[index + 1], bytes[index + 2]);
                dark += (r + g + b) / 3 < 128 ? 1 : 0;
            }
        }

        return dark;
    }

    /// <summary>The share of the pixels sampled every <paramref name="step"/> pixels over a region whose colors differ between two renders by more than <paramref name="tolerance"/> in a channel.</summary>
    public static double Differing(byte[] first, byte[] second, int width, int height, int step = 2, int tolerance = 48)
    {
        var (one, oneWidth, oneBgra) = Decode(first);
        var (two, twoWidth, twoBgra) = Decode(second);
        static (int R, int G, int B) Color(byte[] bytes, int stride, bool bgra, int x, int y)
        {
            var index = ((y * stride) + x) * 4;
            return bgra ? (bytes[index + 2], bytes[index + 1], bytes[index]) : (bytes[index], bytes[index + 1], bytes[index + 2]);
        }

        var (sampled, differing) = (0, 0);
        for (var y = 0; y < height; y += step)
        {
            for (var x = 0; x < width; x += step)
            {
                var (a, b) = (Color(one, oneWidth, oneBgra, x, y), Color(two, twoWidth, twoBgra, x, y));
                sampled++;
                differing += Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B))) > tolerance ? 1 : 0;
            }
        }

        return (double)differing / sampled;
    }

    private static (byte[] Bytes, int Width, bool Bgra) Decode(byte[] png)
    {
        using var stream = new MemoryStream(png);
        using var bitmap = new global::Avalonia.Media.Imaging.Bitmap(stream);
        var stride = bitmap.PixelSize.Width * 4;
        var bytes = new byte[stride * bitmap.PixelSize.Height];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(bytes, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new global::Avalonia.PixelRect(bitmap.PixelSize), handle.AddrOfPinnedObject(), bytes.Length, stride);
        }
        finally
        {
            handle.Free();
        }

        return (bytes, bitmap.PixelSize.Width, bitmap.Format == global::Avalonia.Platform.PixelFormat.Bgra8888);
    }
}
