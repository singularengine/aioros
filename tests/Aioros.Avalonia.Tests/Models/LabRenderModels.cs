using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Aioros.Avalonia.Tests.Models;

public sealed class LabTile
{
    public string Name { get; set; } = string.Empty;
}

public sealed class LabPeak
{
    public Point Center { get; set; } = new(300, 100);

    public double Spread { get; set; } = 40;
}

public sealed class LabChart
{
    public List<LabPeak> Peaks { get; set; } = [new()];

    public double MapWidth { get; set; } = 300;

    public double MapHeight { get; set; } = 200;

    public bool IsFlipped { get; set; }

    public bool HasLine { get; set; } = true;

    public List<LabTile> Tiles { get; set; } = [new() { Name = "sea" }, new() { Name = "moss" }];

    public Geometry Shape { get; set; } = Scaled();

    private static StreamGeometry Scaled()
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(10, 10), false);
            context.LineTo(new Point(90, 50));
            context.EndFigure(false);
        }

        geometry.Transform = new ScaleTransform(10, 10);
        return geometry;
    }
}

public static class LabArt
{
    public static FuncValueConverter<LabTile, IBrush?> Tile { get; } = new(static tile => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Colors.Red, 0), new GradientStop(tile?.Name == "sea" ? Colors.Blue : Colors.Green, 1) },
    });
}

public sealed class LabElbow : IMultiValueConverter
{
    public static LabElbow Elbow { get; } = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Count < 2 || values[0] is not Rect from || values[1] is not Rect to || from.Width == 0 || to.Width == 0
            ? new List<Point>()
            : new List<Point> { new(from.Center.X, from.Bottom), new(from.Center.X, (from.Bottom + to.Top) / 2), new(to.Center.X, (from.Bottom + to.Top) / 2), new(to.Center.X, to.Top) };
}

public sealed class LabStrand : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Bases
    {
        get;
        set
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Bases)));
        }
    } = "GAATTC";
}

/// <summary>A text whose code rebuilds its inlines when its model changes, as Helix's strand does in its page's code-behind.</summary>
public sealed class LabStrandText : TextBlock
{
    private LabStrand? _strand;

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_strand is not null)
        {
            _strand.PropertyChanged -= OnChanged;
        }

        _strand = DataContext as LabStrand;
        if (_strand is not null)
        {
            _strand.PropertyChanged += OnChanged;
            Write();
        }
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e) => Write();

    private void Write() => Inlines = [new Run(_strand?.Bases) { Foreground = Brushes.Teal }];
}
