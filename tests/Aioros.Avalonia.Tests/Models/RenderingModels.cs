namespace Aioros.Avalonia.Tests.Models;

public sealed class Reader(double size, double line, double blur)
{
    public Reader()
        : this(15, 24, 2)
    {
    }

    public double BodySize { get; } = size;

    public double BodyLine { get; } = line;

    public double Blur { get; } = blur;
}
