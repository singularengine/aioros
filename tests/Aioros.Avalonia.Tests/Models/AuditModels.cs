using Avalonia.Data.Converters;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class Download(string label) : ObservableObject
{
    public string Label { get; } = label;

    public int Downloads { get; private set; }

    public static Download First { get; } = new("Download");

    public static Download Other { get; } = new("Downloaded · 42 MB");

    [RelayCommand]
    private void Start() => Downloads++;
}

public sealed class Zoomed(double zoom, double angle)
{
    public double Zoom { get; } = zoom;

    public double Angle { get; } = angle;

    public static Zoomed First { get; } = new(1, 0);

    public static Zoomed Other { get; } = new(0.75, 90);
}

public static class Zooms
{
    public static FuncValueConverter<double, ITransform> Scale { get; } = new(zoom => new ScaleTransform(zoom, zoom));

    public static FuncValueConverter<double, ITransform> Turn { get; } = new(angle => new RotateTransform(angle));
}
