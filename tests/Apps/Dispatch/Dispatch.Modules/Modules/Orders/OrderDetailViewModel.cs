using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dispatch.Data;
using Dispatch.Shared;

namespace Dispatch.Modules.Orders;

public enum OrderTab
{
    Summary,
    Timeline,
    Billing,
}

public sealed record OrderDetailData(Order Order, IReadOnlyList<OrderEvent> Timeline);

public sealed record EventRow(string At, string Text);

public sealed partial class OrderDetailViewModel(OrderDetailData data, IOrderSource source) : ObservableObject
{
    public const int PageSize = 5;

    private OrderDetailData _data = data;

    [ObservableProperty]
    public partial OrderTab Tab { get; set; }

    [ObservableProperty]
    public partial bool IsNoteSheetOpen { get; set; }

    [ObservableProperty]
    public partial string NoteText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int TimelinePage { get; set; } = 1;

    [ObservableProperty]
    public partial bool NewestFirst { get; set; }

    public string Title => string.Create(CultureInfo.InvariantCulture, $"Order {_data.Order.Number}");

    public string Customer => _data.Order.Customer;

    public string Total => _data.Order.Total.ToString("0.00", CultureInfo.InvariantCulture);

    public bool IsSummaryTab => Tab == OrderTab.Summary;

    public bool IsTimelineTab => Tab == OrderTab.Timeline;

    public bool IsBillingTab => Tab == OrderTab.Billing;

    private List<OrderEvent> Ordered => NewestFirst ? [.. _data.Timeline.OrderByDescending(static entry => entry.At)] : [.. _data.Timeline.OrderBy(static entry => entry.At)];

    public IReadOnlyList<EventRow> Events => [.. Paging.Slice(Ordered, TimelinePage, PageSize).Select(static entry => new EventRow(entry.At.ToString("MMM d HH:mm", CultureInfo.InvariantCulture), entry.Text))];

    public string TimelineLabel => Paging.Label(TimelinePage, _data.Timeline.Count, PageSize);

    public string OrderLabel => NewestFirst ? "Oldest first" : "Newest first";

    public void Receive(OrderDetailData data)
    {
        _data = data;
        Refresh();
    }

    [RelayCommand]
    private void ShowTab(string tab)
    {
        Tab = Enum.Parse<OrderTab>(tab);
        Refresh();
    }

    [RelayCommand]
    private void OpenNoteSheet()
    {
        IsNoteSheetOpen = true;
        Refresh();
    }

    [RelayCommand]
    private void CloseNoteSheet()
    {
        IsNoteSheetOpen = false;
        Refresh();
    }

    [RelayCommand]
    private async Task SaveNoteAsync()
    {
        if (NoteText.Length > 0)
        {
            await source.AddNoteAsync(_data.Order.Number, NoteText, CancellationToken.None);
        }

        NoteText = string.Empty;
        IsNoteSheetOpen = false;
        Refresh();
    }

    [RelayCommand]
    private void FlipOrder()
    {
        NewestFirst = !NewestFirst;
        TimelinePage = 1;
        Refresh();
    }

    [RelayCommand]
    private void NextEvents()
    {
        TimelinePage = Paging.Clamp(TimelinePage + 1, _data.Timeline.Count, PageSize);
        Refresh();
    }

    [RelayCommand]
    private void PreviousEvents()
    {
        TimelinePage = Paging.Clamp(TimelinePage - 1, _data.Timeline.Count, PageSize);
        Refresh();
    }

    private void Refresh() => OnPropertyChanged(string.Empty);
}
