using Avalonia;
using Avalonia.Collections;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>A page that draws the model's shaded faces and layers, as the lab's Atelier, Prism and Atlas do.</summary>
public sealed class Studio
{
    public Layer Front { get; init; } = new([new("#ff0000", [new(0, 0), new(40, 0), new(20, 30)]), new("#0000ff", [new(50, 10), new(90, 10), new(70, 40)])]);

    public List<Face> Faces { get; init; } = [new("#ff0000", [new(0, 0), new(40, 0), new(20, 30)]), new("#0000ff", [new(50, 10), new(90, 10), new(70, 40)])];

    public string Accent { get; init; } = "#ff3366";

    public AvaloniaList<Point> Shadow { get; init; } = [new(0, 0), new(80, 10), new(60, 60)];

    public DateTime? FirstDate { get; init; } = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Unspecified);

    public DateTime? LastDate { get; init; } = new DateTime(2026, 3, 31, 0, 0, 0, DateTimeKind.Unspecified);

    public DateTime? Picked { get; init; } = new DateTime(2026, 3, 10, 0, 0, 0, DateTimeKind.Unspecified);

    public List<string> Toasts { get; init; } = [];

    public Vector Offset { get; init; } = new(0, 0);

    public double Zoom { get; init; } = 0.5;

    public string Caption { get; init; } = "Save";

    public string Hint { get; init; } = "Search places";

    public string Texture { get; init; } = "halves";

    public List<string> Textures { get; init; } = ["halves"];

    public static Studio Other { get; } = new()
    {
        Front = new([new("#00aa00", [new(10, 10), new(60, 10), new(30, 50)])]),
        Faces = [new("#00aa00", [new(10, 10), new(60, 10), new(30, 50)]), new("#ff8800", [new(0, 40), new(30, 0), new(60, 40)]), new("#123456", [new(70, 0), new(100, 30), new(70, 30)])],
        Accent = "#2255ee",
        Shadow = [new(10, 20), new(90, 0), new(40, 70)],
        FirstDate = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Unspecified),
        LastDate = null,
        Picked = new DateTime(2026, 4, 20, 0, 0, 0, DateTimeKind.Unspecified),
        Toasts = ["Sent"],
        Offset = new(40, 30),
        Zoom = 0.75,
        Caption = "Saved",
        Hint = "Search regions",
        Texture = "dot",
    };
}

/// <summary>One layer of a chart: faces drawn in a canvas.</summary>
public sealed record Layer(List<Face> Faces);

/// <summary>A projected face with its color.</summary>
public sealed record Face(string Fill, List<Point> Corners)
{
    public AvaloniaList<Point> Points => [.. Corners];
}

/// <summary>A brush from a color's hexadecimal text, as Atelier's swatches and Pulse's avatars take theirs.</summary>
public sealed class HexBrush : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        value is string text ? new SolidColorBrush(Color.Parse(text)) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>A control that draws nothing and shows a window notification for every text added to its list, as Ledger's toaster does.</summary>
public sealed class QuietToaster : global::Avalonia.Controls.Control
{
    public static readonly StyledProperty<IEnumerable<string>?> ItemsProperty = AvaloniaProperty.Register<QuietToaster, IEnumerable<string>?>(nameof(Items));

    public IEnumerable<string>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }
}

/// <summary>A control that draws its list itself, whose bound list the page shows.</summary>
public sealed class Marquee : global::Avalonia.Controls.Control
{
    public static readonly StyledProperty<IEnumerable<string>?> ItemsProperty = AvaloniaProperty.Register<Marquee, IEnumerable<string>?>(nameof(Items));

    public IEnumerable<string>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public override void Render(global::Avalonia.Media.DrawingContext context) => context.DrawRectangle(Brushes.Red, null, new Rect(0, 0, 10 * (Items?.Count() ?? 0), 10));
}

/// <summary>A turntable of faces the model paints with its materials' gradients, as Atelier's stage does.</summary>
public sealed class Turntable
{
    private static readonly IBrush Stripes = new global::Avalonia.Media.Immutable.ImmutableLinearGradientBrush(
        [new(0, Colors.Orange), new(0.5, Colors.Orange), new(0.5, Colors.Brown), new(1, Colors.Brown)],
        spreadMethod: GradientSpreadMethod.Repeat,
        startPoint: new RelativePoint(0, 0, RelativeUnit.Absolute),
        endPoint: new RelativePoint(6, 6, RelativeUnit.Absolute));

    private static readonly IBrush Glow = new global::Avalonia.Media.Immutable.ImmutableRadialGradientBrush([new(0, Colors.White), new(1, Colors.Teal)], radiusX: new RelativeScalar(0.5, RelativeUnit.Relative), radiusY: new RelativeScalar(0.5, RelativeUnit.Relative));

    private static readonly IBrush Across = new global::Avalonia.Media.Immutable.ImmutableLinearGradientBrush([new(0, Colors.Red), new(1, Colors.Blue)]);

    public static Turntable Other { get; } = new() { Facets = [new(Glow, [new(0, 0), new(60, 0), new(60, 50), new(0, 50)]), new(Brushes.Green, [new(70, 0), new(110, 20), new(70, 50)])] };

    public static Turntable Angled { get; } = new() { Facets = [new(Brushes.Green, [new(0, 0), new(40, 0), new(20, 30)]), new(Across, [new(50, 0), new(90, 0), new(70, 30)])] };

    public List<Facet> Facets { get; init; } = [new(Stripes, [new(0, 0), new(60, 0), new(60, 50), new(0, 50)]), new(Brushes.Navy, [new(70, 0), new(110, 20), new(70, 50)])];

    public AvaloniaList<Point> Lid { get; init; } = [new(0, 0), new(100, 0), new(50, 30)];
}

public sealed record Facet(IBrush Paint, List<Point> Corners)
{
    public AvaloniaList<Point> Points => [.. Corners];
}
