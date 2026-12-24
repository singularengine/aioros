using Avalonia;
using Avalonia.Collections;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Styling;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>A page whose drawings, layers and ranges the model gives (Mission Control's charts, Aurora's covers and track).</summary>
public sealed class Telemetry
{
    public bool IsLight { get; init; }

    public double CursorX { get; init; } = 40;

    public double Duration { get; init; } = 200;

    public double Position { get; init; } = 50;

    public bool Shown { get; init; } = true;

    public double Angle { get; init; } = 20;

    public double Scale { get; init; } = 1.2;

    public string Accent { get; init; } = "#ff3366";

    public string Glyph { get; init; } = "M0,0 L20,20 L0,20 Z";

    public AvaloniaList<Point> Spark { get; init; } = [new(0, 10), new(20, 0), new(40, 15)];

    public List<Probe> Readings { get; init; } = [new("#ff0000", "#0000ff", true, 0.5, 1), new("#00ff00", "#ffff00", false, 1, 2)];

    public static Telemetry Other { get; } = new()
    {
        IsLight = true,
        CursorX = 120,
        Duration = 80,
        Position = 60,
        Shown = false,
        Angle = -35,
        Scale = 0.7,
        Accent = "#2255ee",
        Glyph = "M0,0 L30,0 L30,10 L0,10 Z M5,20 L25,20 L15,40 Z",
        Spark = [new(0, 0), new(10, 30), new(60, 5), new(80, 25)],
        Readings = [new("#123456", "#abcdef", false, 0.8, 3), new("#ff8800", "#0088ff", true, 0.3, 1), new("#00aa00", "#aa00aa", true, 1, 2)],
    };
}

public sealed record Probe(string From, string To, bool On, double Fade, int Layer)
{
    public string Glyph => On ? "M0,0 L20,20 L0,20 Z" : "M0,0 L20,0 L20,20 Z";

    public double Left => Layer * 14.0;

    public AvaloniaList<Point> Spark => On ? [new(0, 20), new(30, 0)] : [new(0, 0), new(50, 20), new(60, 10)];
}

/// <summary>A color from its hexadecimal text, with the alpha its parameter gives in hexadecimal (Aurora's glow).</summary>
public sealed class Hex : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
    {
        if (value is not string text)
        {
            return null;
        }

        var color = Color.Parse(text);
        return parameter is string alpha ? Color.FromArgb(byte.Parse(alpha, System.Globalization.NumberStyles.HexNumber, culture), color.R, color.G, color.B) : color;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>The light variant for true, the dark one otherwise (Mission Control's theme switch).</summary>
public sealed class LightSwitch : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value is true ? ThemeVariant.Light : ThemeVariant.Dark;

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>A piece's shape from whether it is on, as Chess's pieces take their geometry from their kind.</summary>
public sealed class Shape : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        Geometry.Parse(value is true ? "M10,0 L20,30 L0,30 Z" : "M0,0 L40,0 L40,10 L0,10 Z");

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}
