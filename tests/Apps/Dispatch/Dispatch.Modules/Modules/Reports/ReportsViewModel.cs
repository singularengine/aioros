using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dispatch.Data;
using Dispatch.Shared;

namespace Dispatch.Modules.Reports;

public sealed record ReportLine(string Label, string Jobs, string Revenue);

public sealed partial class ReportsViewModel(IReadOnlyList<ReportRow> data) : ObservableObject
{
    public const int PageSize = 12;

    private IReadOnlyList<ReportRow> _data = data;

    [ObservableProperty]
    public partial ReportPeriod Period { get; set; } = ReportPeriod.Month;

    [ObservableProperty]
    public partial bool IsGrouped { get; set; }

    [ObservableProperty]
    public partial bool IncludeWeekends { get; set; } = true;

    [ObservableProperty]
    public partial int Page { get; set; } = 1;

    [ObservableProperty]
    public partial DateOnly? Day { get; set; }

    [ObservableProperty]
    public partial bool IsExportOpen { get; set; }

    [ObservableProperty]
    public partial ExportFormat Format { get; set; }

    [ObservableProperty]
    public partial string Feedback { get; set; } = string.Empty;

    private static readonly DateOnly End = new(2026, 11, 29);

    private List<ReportRow> InPeriod =>
        [.. _data.Where(row => row.Day > End.AddDays(-Days) && row.Day <= End && (IncludeWeekends || row.Day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) && (Day is null || row.Day == Day))];

    private int Days => Period switch { ReportPeriod.Week => 7, ReportPeriod.Month => 30, _ => 90 };

    private List<ReportLine> Lines => IsGrouped
        ? [.. InPeriod.GroupBy(static row => row.Region).OrderBy(static group => group.Key, StringComparer.Ordinal).Select(static group => new ReportLine(group.Key, group.Sum(static row => row.Jobs).ToString(CultureInfo.InvariantCulture), group.Sum(static row => row.Revenue).ToString("0.00", CultureInfo.InvariantCulture)))]
        : [.. InPeriod.Select(static row => new ReportLine(row.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " " + row.Region, row.Jobs.ToString(CultureInfo.InvariantCulture), row.Revenue.ToString("0.00", CultureInfo.InvariantCulture)))];

    public IReadOnlyList<ReportLine> Rows => Paging.Slice(Lines, Page, PageSize);

    public string PageLabel => Paging.Label(Page, Lines.Count, PageSize);

    public string PeriodLabel => "Period: " + Period;

    public string GroupingLabel => IsGrouped ? "Show days" : "Group by region";

    public string WeekendLabel => IncludeWeekends ? "Skip weekends" : "Include weekends";

    public string DayLabel => Day is { } day ? "Day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "Every day";

    public string FormatLabel => "Format: " + Format;

    public string BarColor => Period switch { ReportPeriod.Week => "#2E7D32", ReportPeriod.Month => "#1565C0", _ => "#6A1B9A" };

    public double BarHeight => Math.Min(120, InPeriod.Sum(static row => row.Jobs) / 4.0);

    public bool HasFeedback => Feedback.Length > 0;

    public void Receive(IReadOnlyList<ReportRow> data)
    {
        _data = data;
        Refresh();
    }

    [RelayCommand]
    private void SetPeriod(string period)
    {
        Period = Enum.Parse<ReportPeriod>(period);
        Page = 1;
        Refresh();
    }

    [RelayCommand]
    private void ToggleGrouping()
    {
        IsGrouped = !IsGrouped;
        Page = 1;
        Refresh();
    }

    [RelayCommand]
    private void ToggleWeekends()
    {
        IncludeWeekends = !IncludeWeekends;
        Page = 1;
        Refresh();
    }

    [RelayCommand]
    private void PickFirstDay()
    {
        Day = End.AddDays(-2);
        Page = 1;
        Refresh();
    }

    [RelayCommand]
    private void ClearDay()
    {
        Day = null;
        Refresh();
    }

    [RelayCommand]
    private void NextPage()
    {
        Page = Paging.Clamp(Page + 1, Lines.Count, PageSize);
        Refresh();
    }

    [RelayCommand]
    private void PreviousPage()
    {
        Page = Paging.Clamp(Page - 1, Lines.Count, PageSize);
        Refresh();
    }

    [RelayCommand]
    private void OpenExport()
    {
        IsExportOpen = true;
        Refresh();
    }

    [RelayCommand]
    private void SetFormat(string format)
    {
        Format = Enum.Parse<ExportFormat>(format);
        Refresh();
    }

    [RelayCommand]
    private void Export()
    {
        Feedback = string.Create(CultureInfo.InvariantCulture, $"Exported {Lines.Count} lines as {Format} for {Period}");
        IsExportOpen = false;
        Refresh();
    }

    [RelayCommand]
    private void CloseExport()
    {
        IsExportOpen = false;
        Refresh();
    }

    private void Refresh() => OnPropertyChanged(string.Empty);
}
