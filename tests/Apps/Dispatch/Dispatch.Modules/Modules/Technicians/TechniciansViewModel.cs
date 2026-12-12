using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dispatch.Data;
using Dispatch.Shared;

namespace Dispatch.Modules.Technicians;

public enum AvailabilityView
{
    Today,
    Week,
}

public sealed record TechniciansData(IReadOnlyList<Technician> Technicians, IReadOnlyList<Shift> Shifts);

public sealed record TechnicianRow(Guid Id, string Name, string Skill, string Zone, string Duty, bool IsPinned)
{
    public string PinText => (IsPinned ? "Unpin " : "Pin ") + Name;
}

public sealed record ShiftRow(string Day, string Hours);

public sealed partial class TechniciansViewModel(TechniciansData data, ITechnicianSource source) : ObservableObject
{
    public const int PageSize = 7;

    private TechniciansData _data = data;

    [ObservableProperty]
    public partial string Skill { get; set; } = "all";

    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowOffDuty { get; set; }

    [ObservableProperty]
    public partial int Page { get; set; } = 1;

    [ObservableProperty]
    public partial Guid? SelectedId { get; set; }

    [ObservableProperty]
    public partial AvailabilityView Availability { get; set; }

    [ObservableProperty]
    public partial TimeOnly? StartsBefore { get; set; }

    [ObservableProperty]
    public partial bool IsAssignSheetOpen { get; set; }

    [ObservableProperty]
    public partial string AssignOrder { get; set; } = string.Empty;

    public HashSet<Guid> Pinned { get; set; } = [];

    [ObservableProperty]
    public partial string Feedback { get; set; } = string.Empty;

    public IReadOnlyList<string> Skills => ["all", .. _data.Technicians.Select(static technician => technician.Skill).Distinct().Order(StringComparer.Ordinal)];

    private List<Technician> Filtered =>
        [.. _data.Technicians
            .Where(technician => (Skill == "all" || technician.Skill == Skill) && (ShowOffDuty || technician.OnDuty) && (Search.Length == 0 || technician.Name.Contains(Search, StringComparison.OrdinalIgnoreCase)))
            .Where(technician => StartsBefore is null || _data.Shifts.Any(shift => shift.TechnicianId == technician.Id && shift.Start < StartsBefore))
            .OrderByDescending(technician => Pinned.Contains(technician.Id))];

    public IReadOnlyList<TechnicianRow> Rows => [.. Paging.Slice(Filtered, Page, PageSize).Select(technician => new TechnicianRow(technician.Id, technician.Name, technician.Skill, technician.Zone, technician.OnDuty ? "On duty" : "Off duty", Pinned.Contains(technician.Id)))];

    public string PageLabel => Paging.Label(Page, Filtered.Count, PageSize);

    public string SkillLabel => "Skill: " + Skill;

    public string DutyLabel => ShowOffDuty ? "Hide off duty" : "Show off duty";

    public string StartsLabel => StartsBefore is { } time ? "Starts before " + time.ToString("HH:mm", CultureInfo.InvariantCulture) : "Any start";

    public Technician? Selected => _data.Technicians.FirstOrDefault(technician => technician.Id == SelectedId);

    public bool HasSelection => Selected is not null;

    public string SelectedName => Selected?.Name ?? string.Empty;

    public IReadOnlyList<ShiftRow> Shifts =>
        Selected is { } technician
            ? [.. _data.Shifts.Where(shift => shift.TechnicianId == technician.Id && (Availability == AvailabilityView.Week || shift.Day == DayOfWeek.Monday)).Select(static shift => new ShiftRow(shift.Day.ToString(), shift.Start.ToString("HH:mm", CultureInfo.InvariantCulture) + "–" + shift.End.ToString("HH:mm", CultureInfo.InvariantCulture)))]
            : [];

    public string AvailabilityLabel => Availability == AvailabilityView.Week ? "This week" : "Today";

    public bool HasFeedback => Feedback.Length > 0;

    public void Receive(TechniciansData data)
    {
        _data = data;
        Refresh();
    }

    [RelayCommand]
    private void NextSkill()
    {
        var skills = Skills;
        Skill = skills[(skills.ToList().IndexOf(Skill) + 1) % skills.Count];
        Page = 1;
        Refresh();
    }

    [RelayCommand]
    private void ToggleOffDuty()
    {
        ShowOffDuty = !ShowOffDuty;
        Page = 1;
        Refresh();
    }

    [RelayCommand]
    private void EarlyStarters()
    {
        StartsBefore = new TimeOnly(8, 30);
        Page = 1;
        Refresh();
    }

    [RelayCommand]
    private void ApplySearch()
    {
        Page = 1;
        Refresh();
    }

    [RelayCommand]
    private void NextPage()
    {
        Page = Paging.Clamp(Page + 1, Filtered.Count, PageSize);
        Refresh();
    }

    [RelayCommand]
    private void PreviousPage()
    {
        Page = Paging.Clamp(Page - 1, Filtered.Count, PageSize);
        Refresh();
    }

    [RelayCommand]
    private void Select(Guid id)
    {
        SelectedId = id;
        Refresh();
    }

    [RelayCommand]
    private void Pin(Guid id)
    {
        if (!Pinned.Remove(id))
        {
            Pinned.Add(id);
        }

        Refresh();
    }

    [RelayCommand]
    private void ShowAvailability(string view)
    {
        Availability = Enum.Parse<AvailabilityView>(view);
        Refresh();
    }

    [RelayCommand]
    private void OpenAssign()
    {
        IsAssignSheetOpen = true;
        Refresh();
    }

    [RelayCommand]
    private void CloseAssign()
    {
        IsAssignSheetOpen = false;
        Refresh();
    }

    [RelayCommand]
    private async Task AssignAsync()
    {
        if (SelectedId is { } id && int.TryParse(AssignOrder, NumberStyles.Integer, CultureInfo.InvariantCulture, out var order))
        {
            await source.AssignAsync(id, order, CancellationToken.None);
            Feedback = string.Create(CultureInfo.InvariantCulture, $"Assigned order {order} to {SelectedName}");
        }

        IsAssignSheetOpen = false;
        Refresh();
    }

    private void Refresh() => OnPropertyChanged(string.Empty);
}
