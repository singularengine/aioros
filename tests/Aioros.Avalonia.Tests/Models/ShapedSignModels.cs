using Avalonia;
using Avalonia.Media;

namespace Aioros.Avalonia.Tests.Models;

public sealed class ShapedSign(string title)
{
    public string Title { get; } = title;

    public Geometry Shape { get; } = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, 40, 20)), new RectangleGeometry(new Rect(4, 4, 32, 12)));
}
