using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dispatch.Data;

namespace Dispatch.Modules.Overview;

public sealed record RegionChip(string Name, bool IsOn);

public sealed record ActivityRow(string Time, string Region, string Text);

public sealed partial class OverviewViewModel(OverviewSnapshot data) : ObservableObject
{
    private OverviewSnapshot _data = data;

    [ObservableProperty]
    public partial string Region { get; set; } = "all";

    [ObservableProperty]
    public partial ReportPeriod Period { get; set; } = ReportPeriod.Week;

    [ObservableProperty]
    public partial bool IsAnnouncementOpen { get; set; }

    [ObservableProperty]
    public partial bool IsActivityExpanded { get; set; }

    public IReadOnlyList<Kpi> Kpis => _data.Kpis;

    public IReadOnlyList<RegionChip> Regions => [new RegionChip("all", Region == "all"), .. _data.Regions.Select(name => new RegionChip(name, Region == name))];

    public IReadOnlyList<ActivityRow> Activity =>
        [.. _data.Activity.Where(entry => Region == "all" || entry.Region == Region).Take(IsActivityExpanded ? 30 : 5).Select(static entry => new ActivityRow(entry.At.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture), entry.Region, entry.Text))];

    public string PeriodLabel => "Showing the last " + Period.ToString().ToLowerInvariant();

    public string ActivityToggleLabel => IsActivityExpanded ? "Show less activity" : "Show all activity";

    public string Announcement => _data.Announcement;

    public void Receive(OverviewSnapshot data)
    {
        _data = data;
        Refresh();
    }

    [RelayCommand]
    private void SetRegion(string name)
    {
        Region = name;
        Refresh();
    }

    [RelayCommand]
    private void SetPeriod(string period)
    {
        Period = Enum.Parse<ReportPeriod>(period);
        Refresh();
    }

    [RelayCommand]
    private void ToggleActivity()
    {
        IsActivityExpanded = !IsActivityExpanded;
        Refresh();
    }

    [RelayCommand]
    private void OpenAnnouncement()
    {
        IsAnnouncementOpen = true;
        Refresh();
    }

    [RelayCommand]
    private void CloseAnnouncement()
    {
        IsAnnouncementOpen = false;
        Refresh();
    }

    private void Refresh() => OnPropertyChanged(string.Empty);
}
