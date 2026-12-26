using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Styling;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>A page whose summits, patches, theme, map, legs and links the model gives (the lab's Strata, Patchwork, Docket, Waypoint and Conductor).</summary>
public sealed class Survey
{
    public List<Summit> Summits { get; init; } = [new(30, 20, 12), new(70, 40, 18)];

    public List<Patch> Patches { get; init; } = [new(0), new(90)];

    public string Theme { get; init; } = "dark";

    public double MapWidth { get; init; } = 120;

    public double MapHeight { get; init; } = 80;

    public double Marker { get; init; } = 10;

    public List<Leg> Legs { get; init; } = [new("#e4572e", 30), new("#17bebb", 70)];

    public List<Leg> Fleet { get; init; } = [.. Enumerable.Range(0, 30).Select(index => new Leg($"Vessel {index}", index * 3))];

    public List<Link> Links { get; init; } = [new(new(10, 20), new(40, 20), new(40, 60), new(70, 60))];

    public double Zoom { get; init; } = 1;

    public static Survey Other { get; } = new()
    {
        Zoom = 1.2,
        Summits = [new(50, 50, 30), new(20, 70, 10), new(90, 15, 8)],
        Patches = [new(180), new(270), new(45)],
        Theme = "light",
        MapWidth = 180,
        MapHeight = 120,
        Marker = 60,
        Legs = [new("#7768ae", 55), new("#ffc914", 10), new("#3bb273", 90)],
        Fleet = [.. Enumerable.Range(0, 40).Select(index => new Leg($"Ship {index}", 100 - index))],
        Links = [new(new(20, 80), new(60, 80), new(60, 20), new(100, 20)), new(new(100, 20), new(130, 20), new(130, 90), new(160, 90))],
    };
}

public sealed record Summit(double X, double Y, double Spread)
{
    public Point Center => new(X, Y);

    public Rect Box => new(X - Spread, Y - Spread, Spread * 2, Spread * 2);
}

public sealed record Patch(int Turn);

public sealed record Leg(string Color, double Progress);

public sealed record Link(Point From, Point First, Point Second, Point To);

/// <summary>A patch's turn as a rotation, as Patchwork's <c>TurnConverter</c> gives one.</summary>
public sealed class Turns : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        TransformOperations.Parse(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"rotate({value as int? ?? 0}deg)"));

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>A turn scaled by a setting, which a plans file cannot rebuild.</summary>
public sealed class ScaledTurns : IValueConverter
{
    public int Step { get; set; } = 1;

    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        TransformOperations.Parse(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"rotate({(value as int? ?? 0) * Step}deg)"));

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>A theme from its name, as Docket's <c>Themes.Variant</c> turns its model's theme into a variant.</summary>
public static class Schemes
{
    public static ThemeVariant Sepia { get; } = new("Sepia", ThemeVariant.Light);

    public static FuncValueConverter<string, ThemeVariant> Variant { get; } = new(name => name switch
    {
        "dark" => ThemeVariant.Dark,
        "sepia" => Sepia,
        _ => ThemeVariant.Light,
    });
}

/// <summary>A theme from a name with a setting, which a plans file cannot rebuild.</summary>
public sealed class DimSwitch : IValueConverter
{
    public bool Dim { get; set; } = true;

    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => Dim ? ThemeVariant.Dark : ThemeVariant.Light;

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>A zoom as a scale and two boxes as the line between their centers, as Kinship's <c>ZoomTransform</c> and <c>Connector</c> give them.</summary>
public static class Charts
{
    public static FuncValueConverter<double, ITransform> Scale { get; } = new(zoom => new ScaleTransform(zoom, zoom));

    public static IMultiValueConverter Link { get; } = new FuncMultiValueConverter<object?, IList<Point>>(boxes =>
        boxes.OfType<Rect>().Select(static box => box.Center).ToList());
}

/// <summary>A pedigree's zoom the visitor steps, as Kinship's "+" does.</summary>
public sealed partial class Pedigree : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial double Zoom { get; set; } = 1;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ZoomIn() => Zoom = Math.Round(Zoom + 0.1, 1);
}
