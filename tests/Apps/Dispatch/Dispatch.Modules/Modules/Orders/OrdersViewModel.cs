using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dispatch.Data;
using Dispatch.Shared;

namespace Dispatch.Modules.Orders;

public sealed record OrderRow(int Number, string Customer, string Status, string Priority, string Placed, string Total, bool IsChecked)
{
    public string Title => string.Create(CultureInfo.InvariantCulture, $"Order {Number}");

    public string CheckText => string.Create(CultureInfo.InvariantCulture, $"{(IsChecked ? "Unmark" : "Mark")} {Number}");

    public string Href => string.Create(CultureInfo.InvariantCulture, $"/orders/{Number}");
}

public sealed record StatusChip(string Key, string Label, bool IsOn);

public sealed partial class OrdersViewModel(IReadOnlyList<Order> data, IOrderSource source) : ObservableObject
{
    public const int PageSize = 10;

    private IReadOnlyList<Order> _data = data;

    [ObservableProperty]
    public partial OrderStatus? Status { get; set; }

    [ObservableProperty]
    public partial Priority? MinimumPriority { get; set; }

    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    [ObservableProperty]
    public partial DateOnly? PlacedFrom { get; set; }

    [ObservableProperty]
    public partial int Page { get; set; } = 1;

    [ObservableProperty]
    public partial int? SelectedNumber { get; set; }

    [ObservableProperty]
    public partial bool IsDetailOpen { get; set; }

    [ObservableProperty]
    public partial bool IsConfirmOpen { get; set; }

    public List<int> Marked { get; set; } = [];

    [ObservableProperty]
    public partial string Feedback { get; set; } = string.Empty;

    public IReadOnlyList<StatusChip> Statuses =>
        [new StatusChip(string.Empty, "Every status", Status is null), .. Enum.GetValues<OrderStatus>().Select(status => new StatusChip(status.ToString(), status.ToString(), Status == status))];

    private List<Order> Filtered =>
        [.. _data.Where(order => (Status is null || order.Status == Status) && (MinimumPriority is null || order.Priority >= MinimumPriority) && (PlacedFrom is null || order.Placed >= PlacedFrom) && (Search.Length == 0 || order.Customer.Contains(Search, StringComparison.OrdinalIgnoreCase)))];

    public IReadOnlyList<OrderRow> Rows => [.. Paging.Slice(Filtered, Page, PageSize).Select(order => new OrderRow(order.Number, order.Customer, order.Status.ToString(), order.Priority.ToString(), order.Placed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), order.Total.ToString("0.00", CultureInfo.InvariantCulture), Marked.Contains(order.Number)))];

    public string PageLabel => Paging.Label(Page, Filtered.Count, PageSize);

    public string PriorityLabel => MinimumPriority is { } priority ? "Priority " + priority + " and up" : "Any priority";

    public string PlacedLabel => PlacedFrom is { } from ? "Placed from " + from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "Placed any time";

    public Order? Selected => _data.FirstOrDefault(order => order.Number == SelectedNumber);

    public string DetailTitle => Selected is { } order ? string.Create(CultureInfo.InvariantCulture, $"Order {order.Number} for {order.Customer}") : string.Empty;

    public string DetailAddress => Selected?.Address ?? string.Empty;

    public string DetailTechnician => Selected?.TechnicianId ?? "Unassigned";

    public bool HasMarked => Marked.Count > 0;

    public string MarkedLabel => string.Create(CultureInfo.InvariantCulture, $"{Marked.Count} marked");

    public bool HasFeedback => Feedback.Length > 0;

    public void Receive(IReadOnlyList<Order> data)
    {
        _data = data;
        Refresh();
    }

    [RelayCommand]
    private void SetStatus(string key)
    {
        Status = Enum.TryParse<OrderStatus>(key, out var status) ? status : null;
        Page = 1;
        Refresh();
    }

    [RelayCommand]
    private void RaisePriority()
    {
        MinimumPriority = MinimumPriority switch { null => Priority.Normal, Priority.Urgent => null, { } priority => priority + 1 };
        Page = 1;
        Refresh();
    }

    [RelayCommand]
    private void PlacedThisWeek()
    {
        PlacedFrom = new DateOnly(2026, 11, 24);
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
    private void Open(int number)
    {
        SelectedNumber = number;
        IsDetailOpen = true;
        Refresh();
    }

    [RelayCommand]
    private void CloseDetail()
    {
        IsDetailOpen = false;
        Refresh();
    }

    [RelayCommand]
    private void Mark(int number)
    {
        if (!Marked.Remove(number))
        {
            Marked.Add(number);
        }

        Refresh();
    }

    [RelayCommand]
    private void AskCancel()
    {
        IsConfirmOpen = true;
        Refresh();
    }

    [RelayCommand]
    private void KeepOrders()
    {
        IsConfirmOpen = false;
        Refresh();
    }

    [RelayCommand]
    private async Task CancelMarkedAsync()
    {
        await source.CancelAsync([.. Marked], CancellationToken.None);
        Feedback = "Cancelled " + string.Join(", ", Marked.Order());
        Marked.Clear();
        IsConfirmOpen = false;
        Refresh();
    }

    private void Refresh() => OnPropertyChanged(string.Empty);
}
