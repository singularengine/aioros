using System.Collections.Immutable;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>A rectangle in a render's pixels, from its left and top edges.</summary>
internal readonly record struct Box(double X, double Y, double Width, double Height)
{
    public static readonly Box Empty = new(0, 0, 0, 0);

    public double Right => X + Width;

    public double Bottom => Y + Height;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public Box Intersect(Box other)
    {
        var (left, top) = (Math.Max(X, other.X), Math.Max(Y, other.Y));
        var (right, bottom) = (Math.Min(Right, other.Right), Math.Min(Bottom, other.Bottom));
        return right > left && bottom > top ? new Box(left, top, right - left, bottom - top) : Empty;
    }

    public Box From(Box origin) => new(X - origin.X, Y - origin.Y, Width, Height);

    public bool Contains(double x, double y, double margin) => x >= X - margin && x <= Right + margin && y >= Y - margin && y <= Bottom + margin;

    public override string ToString() => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{X:0.#},{Y:0.#} {Width:0.#}x{Height:0.#}");
}

/// <summary>
/// What a render shows of one element the case's XAML declares, found by its place in that XAML on both targets: its box,
/// what of it its clipping ancestors leave visible, whether it is shown, and for a text its lines and whether it is trimmed.
/// </summary>
internal sealed record MeasuredElement(string Place, string Type, Box Box, Box Visible, bool Shown, int Lines, bool Trimmed);

/// <summary>A text a render draws, with the bounds of its glyph lines.</summary>
internal sealed record MeasuredText(string Text, Box Box);

/// <summary>A render's pixels, four bytes per pixel in blue, green, red and alpha order.</summary>
internal sealed record Pixels(int Width, int Height, byte[] Bgra)
{
    public (byte R, byte G, byte B)? At(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return null;
        }

        var at = ((y * Width) + x) * 4;
        return (Bgra[at + 2], Bgra[at + 1], Bgra[at]);
    }
}

/// <summary>One target's render of a page of cases: every declared element it shows, its texts and its pixels.</summary>
internal sealed record MeasuredPage(ImmutableArray<MeasuredElement> Elements, ImmutableArray<MeasuredText> Texts, Pixels Pixels)
{
    /// <summary>The web's markup of each case's frame, for the report.</summary>
    public ImmutableDictionary<string, string> Html { get; init; } = ImmutableDictionary<string, string>.Empty;
}
