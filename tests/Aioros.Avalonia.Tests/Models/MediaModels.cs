using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Aioros.Avalonia.Tests.Models;

public sealed class TextureModel
{
    public string Texture { get; set; } = "halves";
}

public sealed class AssetTextures : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string name ? new Bitmap(AssetLoader.Open(new Uri($"avares://Aioros.Avalonia.Tests/Assets/{name}.png"))) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class DrawnPictures
{
    private Bitmap? _drawn;

    private Bitmap? _scaled;

    public Bitmap Drawn => _drawn ??= Draw();

    public Bitmap Scaled => _scaled ??= Bitmap.DecodeToWidth(AssetLoader.Open(new Uri("avares://Aioros.Avalonia.Tests/Assets/halves.png")), 20);

    private static WriteableBitmap Draw()
    {
        var bitmap = new WriteableBitmap(new PixelSize(3, 3), new Vector(96, 96), global::Avalonia.Platform.PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var buffer = bitmap.Lock();
        var pixels = new byte[buffer.RowBytes * 3];
        Array.Fill(pixels, (byte)0x80);
        System.Runtime.InteropServices.Marshal.Copy(pixels, 0, buffer.Address, pixels.Length);
        return bitmap;
    }
}

public sealed class AssetPicture
{
    public string Texture { get; set; } = "halves";

    public double Side { get; set; } = 80;

    public Bitmap Picture => new(AssetLoader.Open(new Uri($"avares://Aioros.Avalonia.Tests/Assets/{Texture}.png")));
}

public sealed class TexturedBasket
{
    public List<TextureModel> Lines { get; init; } = [];
}
