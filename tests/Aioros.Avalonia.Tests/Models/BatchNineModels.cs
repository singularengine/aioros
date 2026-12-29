using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>A course of Gather's picker, drawn by an implicit data template.</summary>
public sealed record LabCourse(int Index, string Name, int Price);

/// <summary>Gather's course picker: records with no item template, a template for their type in the page's data templates.</summary>
public sealed partial class LabMenu : ObservableObject
{
    public ObservableCollection<LabCourse> Courses { get; set; } = [new(0, "Taster: a paperweight", 45), new(1, "Full day: a bowl", 120), new(2, "Weekend: a vase", 260)];

    [ObservableProperty]
    public partial LabCourse? Picked { get; set; }
}

/// <summary>A hire of Piste's grid, sorted by the days until it is due back.</summary>
public sealed record LabRental(string Kit, int Due);

/// <summary>Piste's hires: a list its filter clears and refills, a selection, and a hire added without clearing.</summary>
public sealed partial class LabHires : ObservableObject
{
    public static IReadOnlyList<LabRental> All { get; } = [new("Rossignol", 0), new("Salomon", 0), new("Burton", -1), new("Atomic", 1), new("Head", 2), new("Smith helmet", 0)];

    public ObservableCollection<LabRental> Shown { get; } = [.. All];

    [ObservableProperty]
    public partial LabRental? Selected { get; set; }

    /// <summary>Piste filtered to its overdue hires: the list cleared, Burton added back.</summary>
    public static LabHires Overdue()
    {
        var hires = new LabHires();
        hires.Shown.Clear();
        hires.Shown.Add(All[2]);
        return hires;
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Deselect() => Selected = null;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Refill()
    {
        Shown.Clear();
        foreach (var hire in All)
        {
            Shown.Add(hire);
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Lend() => Shown.Add(new("Elan snowblades", 0));
}

/// <summary>A session of Gather's: full once its seats are gone and it is not held.</summary>
public sealed partial class LabSession(string time, int seats) : ObservableObject
{
    public string Time { get; } = time;

    public int Seats { get; } = seats;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFull))]
    public partial bool Held { get; set; }

    public bool IsFull => Seats == 0 && !Held;
}

/// <summary>Gather's sessions, whose hold command holds any session not held yet.</summary>
public sealed partial class LabSessions(params LabSession[] sessions) : ObservableObject
{
    public IReadOnlyList<LabSession> Sessions { get; } = sessions;

    public LabSession? Holding { get; private set; }

    public static LabSessions OneFull() => new(new("10:00", 2), new("13:00", 0), new("16:00", 3));

    public static LabSessions Six() => new(new("09:00", 4), new("10:30", 0), new("12:00", 2), new("14:00", 4), new("15:30", 1), new("17:00", 3));

    public static LabSessions TwoFull() => new(new("10:00", 0), new("13:00", 1), new("16:00", 0));

    private static bool CanHold(LabSession session) => !session.Held;

    [CommunityToolkit.Mvvm.Input.RelayCommand(CanExecute = nameof(CanHold))]
    private void Hold(LabSession session)
    {
        session.Held = true;
        Holding = session;
    }
}
