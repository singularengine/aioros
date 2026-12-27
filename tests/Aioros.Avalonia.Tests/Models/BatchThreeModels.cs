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
