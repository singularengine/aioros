using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Aioros.Avalonia.Tests.Models;

public sealed record LabRoast(string Id, string Bean, double Drop, double Development);

public sealed class LabRoastery
{
    public static LabRoastery First { get; } = new([new("a", "Huila", 202, 10), new("b", "Sidamo", 212, 20), new("c", "Cerrado", 222, 30)]);

    public static LabRoastery Other { get; } = new([new("d", "Kona", 226, 30), new("e", "Yirga", 204, 12)]);

    public LabRoastery(IReadOnlyList<LabRoast> roasts) => Roasts = roasts;

    public IReadOnlyList<LabRoast> Roasts { get; }
}

public sealed class LabRoastColour : IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values is not [double drop, double development])
        {
            return null;
        }

        var t = Math.Clamp((drop - 200 + development / 2 - 8) / 26, 0, 1);
        return new SolidColorBrush(Color.FromRgb((byte)(201 - 158 * t), (byte)(166 - 140 * t), (byte)(107 - 91 * t)));
    }
}

public sealed record LabHold(string Id, double Size, bool IsLit);

public sealed class LabWall
{
    public static LabWall First { get; } = new([new("a", 20, false), new("b", 30, true)]);

    public static LabWall Other { get; } = new([new("c", 44, true), new("d", 16, false), new("e", 26, false)]);

    public LabWall(IReadOnlyList<LabHold> holds) => Holds = holds;

    public IReadOnlyList<LabHold> Holds { get; }
}

public sealed record LabBake(string Id, string Name, bool IsLoaf, bool IsPastry, bool IsCake);

public sealed class LabBakery
{
    public static LabBakery First { get; } = new([new("a", "Sourdough", true, false, false), new("b", "Croissant", false, true, false)]);

    public static LabBakery Dozen { get; } = new([new("a", "Sourdough", true, false, false), new("b", "Croissant", false, true, false), new("c", "Sponge", false, false, true), new("d", "Rye", true, false, false), new("e", "Danish", false, true, false), new("f", "Brioche", true, false, false), new("g", "Tart", false, false, true), new("h", "Eclair", false, true, false), new("i", "Bagel", true, false, false), new("j", "Scone", false, true, false)]);

    public static LabBakery Other { get; } = new([new("c", "Sponge", false, false, true), new("d", "Rye", true, false, false), new("e", "Danish", false, true, false)]);

    public LabBakery(IReadOnlyList<LabBake> lines) => Lines = lines;

    public IReadOnlyList<LabBake> Lines { get; }
}

public sealed record LabBakeDay(string Name, IReadOnlyList<LabBake> Lines);

public sealed class LabBakeWeek
{
    public static LabBakeWeek First { get; } = new([new("Fri", LabBakery.First.Lines), new("Sat", LabBakery.Other.Lines)]);

    public static LabBakeWeek Other { get; } = new([new("Fri", LabBakery.Other.Lines), new("Sat", LabBakery.First.Lines), new("Sun", LabBakery.Other.Lines)]);

    public LabBakeWeek(IReadOnlyList<LabBakeDay> days) => Days = days;

    public IReadOnlyList<LabBakeDay> Days { get; }

    public int DayIndex { get; set; }
}

public sealed record LabTally(string Id, string Name, int Count);

public sealed partial class LabCount(params LabTally[] shown) : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public IReadOnlyList<LabTally> Shown { get; } = shown;

    public static LabCount First { get; } = new(new("wren", "Wren", 2), new("robin", "Robin", 0));

    public static LabCount Other { get; } = new(new("jay", "Jay", 1), new("wren", "Wren", 3), new("tit", "Blue tit", 4));

    public string Last { get; private set; } = string.Empty;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Reset(LabTally tally) => Last = "reset " + tally.Name;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Add(LabTally tally) => Last = "added " + tally.Name;
}

public sealed record LabHive(string Id, string Title, bool NeedsFeed);

public sealed partial class LabApiary(params LabHive[] hives) : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public IReadOnlyList<LabHive> Hives { get; } = hives;

    public string Fed { get; private set; } = string.Empty;

    public static LabApiary First { get; } = new(new("h1", "Marigold", false), new("h2", "Clover", true));

    public static LabApiary Other { get; } = new(new("h3", "Heather", true), new("h4", "Thyme", false), new("h5", "Sage", true));

    [CommunityToolkit.Mvvm.Input.RelayCommand(CanExecute = nameof(CanFeed))]
    private void Feed(LabHive? hive) => Fed = hive?.Title ?? string.Empty;

    private static bool CanFeed(LabHive? hive) => hive is { NeedsFeed: true };
}

public sealed class LabPractice(DateTime month, DateTime? day)
{
    public static LabPractice First { get; } = new(new DateTime(2025, 3, 1, 0, 0, 0, DateTimeKind.Local), new DateTime(2025, 3, 18, 0, 0, 0, DateTimeKind.Local));

    public static LabPractice Other { get; } = new(new DateTime(2024, 9, 1, 0, 0, 0, DateTimeKind.Local), new DateTime(2024, 10, 2, 0, 0, 0, DateTimeKind.Local));

    public DateTime Month { get; set; } = month;

    public DateTime? Day { get; set; } = day;
}

public sealed class LabGradeBadge : global::Avalonia.Controls.Primitives.TemplatedControl
{
    public static readonly global::Avalonia.StyledProperty<string> GradeProperty = global::Avalonia.AvaloniaProperty.Register<LabGradeBadge, string>(nameof(Grade), string.Empty);

    public string Grade
    {
        get => GetValue(GradeProperty);
        set => SetValue(GradeProperty, value);
    }

    protected override void OnPropertyChanged(global::Avalonia.AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GradeProperty)
        {
            var number = Grade.Length > 0 && char.IsDigit(Grade[0]) ? Grade[0] - '0' : 0;
            global::Avalonia.Controls.PseudoClassesExtensions.Set(PseudoClasses, ":easy", number <= 4);
            global::Avalonia.Controls.PseudoClassesExtensions.Set(PseudoClasses, ":hard", number >= 7 || Grade.StartsWith("6c", StringComparison.Ordinal));
        }
    }
}

public sealed record LabRoute(string Id, string Name, string Grade);

public sealed class LabCrag(params LabRoute[] routes)
{
    public IReadOnlyList<LabRoute> Routes { get; } = routes;

    public static LabCrag First { get; } = new(new("a", "Slab", "4a"), new("b", "Roof", "7a"), new("c", "Arete", "6a"), new("d", "Crack", "5c"), new("e", "Wall", "6c+"));

    public static LabCrag Other { get; } = new(new("d", "Crack", "5c"), new("e", "Wall", "6c+"), new("a", "Slab", "4a"));
}

public sealed class LabTurnedExpander : global::Avalonia.Controls.Expander
{
    protected override Type StyleKeyOverride => typeof(global::Avalonia.Controls.Expander);

    protected override void OnApplyTemplate(global::Avalonia.Controls.Primitives.TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (e.NameScope.Find("ExpanderHeader") is global::Avalonia.Controls.Primitives.ToggleButton header)
        {
            header.TemplateApplied += static (_, applied) =>
            {
                if (applied.NameScope.Find("ExpandCollapseChevron") is global::Avalonia.Controls.Control chevron)
                {
                    chevron.RenderTransform = new global::Avalonia.Media.RotateTransform(180);
                }
            };
        }
    }
}

public static class LabStores
{
    private static readonly IBrush Low = new SolidColorBrush(Color.Parse("#C8553D"));
    private static readonly IBrush Middle = new SolidColorBrush(Color.Parse("#E0A526"));
    private static readonly IBrush Good = new SolidColorBrush(Color.Parse("#5E9C4A"));

    public static readonly IValueConverter Brush = new FuncValueConverter<int, IBrush>(stores => stores < 30 ? Low : stores < 60 ? Middle : Good);
}

public sealed record LabStoredHive(string Name, int Stores);

public sealed class LabStoredYard(params int[] stores)
{
    public IReadOnlyList<LabStoredHive> Hives { get; } = [.. stores.Select((value, index) => new LabStoredHive("Hive " + index.ToString(CultureInfo.InvariantCulture), value))];
}
