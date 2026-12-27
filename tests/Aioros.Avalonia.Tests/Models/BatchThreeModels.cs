namespace Aioros.Avalonia.Tests.Models;

public sealed record LabSlot(string Label, bool IsFree);

public sealed record LabLane(int Number, IReadOnlyList<LabSlot> Slots);

public sealed class LabPool
{
    public IReadOnlyList<LabLane> Lanes { get; } =
    [
        new(1, [.. Enumerable.Range(6, 8).Select(static hour => new LabSlot($"{hour:00}:00", hour != 8))]),
        new(2, [.. Enumerable.Range(6, 8).Select(static hour => new LabSlot($"{hour:00}:00", true))]),
    ];
}

public sealed record LabJob(string Id, double Hours);

public sealed class LabBoard(IEnumerable<LabJob> jobs)
{
    public System.Collections.ObjectModel.ObservableCollection<LabJob> Jobs { get; } = [.. jobs];

    public static LabJob[] Seed { get; } = [new("J1", 1), new("J2", 0.5), new("J3", 2), new("J4", 0.5)];
}

public sealed record LabTicket(string Id, bool IsReady);

public sealed partial class LabBench(params LabTicket[] tickets) : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public IReadOnlyList<LabTicket> Tickets { get; } = tickets;

    public string Marked { get; private set; } = string.Empty;

    public static LabBench First { get; } = new(new("J1", false), new("J2", true));

    public static LabBench Other { get; } = new(new("J3", true), new("J4", false), new("J5", true));

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void MarkReady(LabTicket? ticket) => Marked = ticket?.Id ?? string.Empty;
}

public sealed record LabDay(string Name);

public sealed class LabWeek(int index)
{
    public IReadOnlyList<LabDay> Days { get; } = [new("Fri 12"), new("Sat 13"), new("Sun 14")];

    public int DayIndex { get; set; } = index;
}

public sealed record LabFinish(int Place, string Name);

public sealed class LabRace(string name, IReadOnlyList<LabFinish> finishes, int picked)
{
    public string Name { get; } = name;

    public IReadOnlyList<LabFinish> Finishes { get; } = finishes;

    public LabFinish? Picked { get; set; } = finishes[picked];
}

public enum LabLeaf
{
    Fern,
    Palm,
}

public static class LabLeaves
{
    public static readonly global::Avalonia.Data.Converters.IValueConverter Shape =
        new global::Avalonia.Data.Converters.FuncValueConverter<LabLeaf, global::Avalonia.Media.Geometry>(static leaf => global::Avalonia.Media.Geometry.Parse(leaf == LabLeaf.Fern ? "M0,0 L10,10" : "M0,10 L10,0"));
}

public sealed record LabPlant(string Name, LabLeaf Leaf);

public sealed class LabGarden(LabPlant? picked)
{
    public LabPlant? Picked { get; } = picked;
}

public sealed class LabLaneDays(DateTime month, DateTime? day)
{
    public static LabLaneDays First { get; } = new(new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Local), new DateTime(2026, 3, 14, 0, 0, 0, DateTimeKind.Local));

    public static LabLaneDays Other { get; } = new(new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Local), new DateTime(2026, 4, 10, 0, 0, 0, DateTimeKind.Local));

    public DateTime Month { get; set; } = month;

    public DateTime? Day { get; set; } = day;

    public DateTime? Opens { get; set; } = new DateTime(2026, 3, 2, 0, 0, 0, DateTimeKind.Local);

    public DateTime? Closes { get; set; } = new DateTime(2026, 4, 30, 0, 0, 0, DateTimeKind.Local);
}

public sealed partial class LabShop : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public System.Collections.ObjectModel.ObservableCollection<LabJob> Jobs { get; } = [.. LabBoard.Seed];

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial LabJob? Selected { get; set; }

    public LabJob? Held { get; private set; }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Hold(LabJob job) => Held = job;
}

public sealed class LabSeries(IReadOnlyList<LabRace> races, int raceIndex)
{
    public IReadOnlyList<LabRace> Races { get; } = races;

    public int RaceIndex { get; set; } = raceIndex;
}
