using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Aioros.Avalonia.Tests.Models;

public sealed record Bottle(string Name, string Style);

public sealed class Rack(Bottle selected, params Bottle[] all)
{
    public IReadOnlyList<Bottle> All { get; } = all;

    public Bottle Selected { get; } = selected;

    public static Rack Red { get; } = new(new("Barolo", "Red"), new("Barolo", "Red"), new("Chablis", "White"), new("Tavel", "Rosé"));

    public static Rack White { get; } = new(new("Chablis", "White"), new("Chablis", "White"), new("Barolo", "Red"));
}

public static class BottleLooks
{
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#8E2B3A"));
    private static readonly IBrush White = new SolidColorBrush(Color.Parse("#D9B95B"));
    private static readonly IBrush Rose = new SolidColorBrush(Color.Parse("#E48A8F"));

    public static readonly IValueConverter Brush = new FuncValueConverter<string, IBrush>(style => style switch
    {
        "Red" => Red,
        "White" => White,
        _ => Rose,
    });
}

public sealed record LoanRow(string Title, bool IsOut);

public sealed partial class Loans(params LoanRow[] rows) : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public IReadOnlyList<LoanRow> Rows { get; } = rows;

    public string Renewed { get; private set; } = string.Empty;

    public static Loans First { get; } = new(new("Wolf Hall", false), new("Middlemarch", true));

    public static Loans Other { get; } = new(new("Middlemarch", true), new("Emma", true), new("Persuasion", false));

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Renew(LoanRow row) => Renewed = row.Title;
}

public sealed record Player(string Name, bool IsAvailable);

public sealed class Squad(params Player[] players)
{
    public IReadOnlyList<Player> Players { get; } = [.. players];

    public int AvailableCount => Players.Count(player => player.IsAvailable);

    public static Squad First { get; } = new(new("Maya", true), new("Rui", false));

    public static Squad Other { get; } = new(new("Maya", true), new("Rui", true), new("Ana", true));
}

public abstract class HouseNode
{
    public abstract string Title { get; }

    public virtual IReadOnlyList<HouseNode> Children => [];
}

public sealed class Duty(string title) : HouseNode
{
    public override string Title => title;
}

public sealed class Space(string title, params Duty[] tasks) : HouseNode
{
    public override string Title => title;

    public override IReadOnlyList<HouseNode> Children => tasks;

    public string Count => $"{tasks.Length} chores";
}

public sealed class House(params Space[] spaces)
{
    public IReadOnlyList<Space> Spaces { get; } = spaces;

    public static House First { get; } = new(new Space("Kitchen", new Duty("Wipe the counters"), new Duty("Mop")), new Space("Hall", new Duty("Hoover")));

    public static House Other { get; } = new(new Space("Bath", new Duty("Scrub the tub")), new Space("Kitchen", new Duty("Bins"), new Duty("Oven"), new Duty("Fridge")));
}

public sealed partial class Lending : CommunityToolkit.Mvvm.ComponentModel.ObservableValidator
{
    private static readonly DateTime Today = new(2026, 4, 4, 0, 0, 0, DateTimeKind.Unspecified);

    public DateTime DueStart { get; } = Today.AddDays(1);

    public DateTime DueEnd { get; } = Today.AddDays(42);

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyDataErrorInfo]
    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Pick a due date.")]
    public partial DateTime? Due { get; set; } = Today.AddDays(21);

    public bool IsOut { get; init; }
}

public sealed class TrailMap(string route, params global::Avalonia.Point[] curve)
{
    public string Route { get; } = route;

    public IList<global::Avalonia.Point> Curve { get; } = curve;

    public static TrailMap First { get; } = new("M10,150 C60,120 90,40 150,60 S260,150 390,30", new(0, 200), new(100, 120), new(300, 40));

    public static TrailMap Other { get; } = new("M20,170 L120,90 L240,120 L380,20", new(0, 210), new(150, 60), new(600, 10), new(620, 10));
}

public sealed record Card(string Caption, string From, string To);

public sealed class CardDeck(params Card[] cards)
{
    public IReadOnlyList<Card> Cards { get; } = cards;

    public int Index { get; set; }
}

public sealed class Gauges(int selected, params Meter[] meters)
{
    public Gauges()
        : this(0, new Meter())
    {
    }

    public IReadOnlyList<Meter> Meters { get; } = meters;

    public Meter Selected { get; set; } = meters[selected];
}

/// <summary>A stone's face as a diagonal gradient from its light to its dark color, as the lab's Chisel draws a sample.</summary>
public static class StoneFaces
{
    public static readonly IValueConverter Face = new FuncValueConverter<string, IBrush>(style => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops = style == "Red" ? [new GradientStop(Colors.White, 0), new GradientStop(Colors.DarkRed, 1)] : [new GradientStop(Colors.Yellow, 0), new GradientStop(Colors.Navy, 1)],
    });
}
