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
