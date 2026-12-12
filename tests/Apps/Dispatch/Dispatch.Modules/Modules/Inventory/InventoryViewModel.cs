using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dispatch.Data;
using Dispatch.Shared;

namespace Dispatch.Modules.Inventory;

public enum InspectorTab
{
    Details,
    Stock,
    Supplier,
}

public sealed record ItemRow(string Sku, string Name, string Category, string Level, int Quantity, bool IsSelected, bool IsChecked)
{
    public string CheckText => (IsChecked ? "Uncheck " : "Check ") + Sku;
}

public sealed record ItemGroup(string Name, IReadOnlyList<ItemRow> Rows);

public sealed record SupplierRow(string Id, string Name, string Region, string Lead);

public sealed record RestockRow(string Sku, string Due, int Quantity);

public sealed record Chip(string Key, string Label, bool IsOn);

public sealed partial class InventoryViewModel : ObservableObject
{
    public const int PageSize = 8;
    public const int SupplierPageSize = 6;
    public const int RestockPageSize = 5;

    private readonly IInventorySource _source;
    private InventorySnapshot _data;

    public InventoryViewModel(InventorySnapshot data, IInventorySource source)
    {
        _data = data;
        _source = source;
    }

    [ObservableProperty]
    public partial string Category { get; set; } = "all";

    [ObservableProperty]
    public partial StockLevel? Level { get; set; }

    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsGrouped { get; set; } = true;

    [ObservableProperty]
    public partial int Page { get; set; } = 1;

    [ObservableProperty]
    public partial string? SelectedSku { get; set; }

    public HashSet<string> CheckedSkus { get; set; } = new(StringComparer.Ordinal);

    [ObservableProperty]
    public partial InspectorTab Tab { get; set; }

    [ObservableProperty]
    public partial bool IsEditorOpen { get; set; }

    [ObservableProperty]
    public partial string DraftName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsPhotoOpen { get; set; }

    [ObservableProperty]
    public partial string SupplierSearch { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int SupplierPage { get; set; } = 1;

    [ObservableProperty]
    public partial int RestockPage { get; set; } = 1;

    [ObservableProperty]
    public partial string Feedback { get; set; } = string.Empty;

    public IReadOnlyList<Chip> Categories =>
        [new Chip("all", "All", Category == "all"), .. _data.Items.Select(static item => item.Category).Distinct().Order(StringComparer.Ordinal).Select(name => new Chip(name, name, Category == name))];

    public IReadOnlyList<Chip> Levels =>
        [new Chip(string.Empty, "Any stock", Level is null), .. Enum.GetValues<StockLevel>().Select(level => new Chip(level.ToString(), level.ToString(), Level == level))];

    private List<Item> Filtered =>
        [.. _data.Items.Where(item => (Category == "all" || item.Category == Category) && (Level is null || item.Level == Level) && (Search.Length == 0 || item.Name.Contains(Search, StringComparison.OrdinalIgnoreCase) || item.Sku.Contains(Search, StringComparison.OrdinalIgnoreCase)))];

    public IReadOnlyList<ItemRow> Rows => [.. Paging.Slice(Filtered, Page, PageSize).Select(Row)];

    public IReadOnlyList<ItemGroup> Groups => [.. Rows.GroupBy(static row => row.Category).Select(static group => new ItemGroup(group.Key, [.. group]))];

    public bool IsFlat => !IsGrouped;

    public string PageLabel => Paging.Label(Page, Filtered.Count, PageSize);

    public string GroupingLabel => IsGrouped ? "Show as list" : "Group by category";

    public string CheckedLabel => string.Create(CultureInfo.InvariantCulture, $"{CheckedSkus.Count} checked");

    public bool HasChecked => CheckedSkus.Count > 0;

    public Item? Selected => _data.Items.FirstOrDefault(item => item.Sku == SelectedSku);

    public bool HasSelection => Selected is not null;

    public string SelectedTitle => Selected is { } item ? item.Sku + " · " + item.Name : string.Empty;

    public string SelectedDetails => Selected is { } item ? item.Category + " · " + item.Location : string.Empty;

    public string SelectedStock => Selected is { } item ? string.Create(CultureInfo.InvariantCulture, $"{item.Quantity} on hand ({item.Level})") : string.Empty;

    public string SelectedSupplier => Selected is { } item ? _data.Suppliers.FirstOrDefault(supplier => supplier.Id == item.SupplierId)?.Name ?? string.Empty : string.Empty;

    public bool IsDetailsTab => Tab == InspectorTab.Details;

    public bool IsStockTab => Tab == InspectorTab.Stock;

    public bool IsSupplierTab => Tab == InspectorTab.Supplier;

    private List<Supplier> FilteredSuppliers => [.. _data.Suppliers.Where(supplier => SupplierSearch.Length == 0 || supplier.Name.Contains(SupplierSearch, StringComparison.OrdinalIgnoreCase) || supplier.Region.Contains(SupplierSearch, StringComparison.OrdinalIgnoreCase))];

    public IReadOnlyList<SupplierRow> Suppliers => [.. Paging.Slice(FilteredSuppliers, SupplierPage, SupplierPageSize).Select(static supplier => new SupplierRow(supplier.Id, supplier.Name, supplier.Region, string.Create(CultureInfo.InvariantCulture, $"{supplier.LeadDays} days")))];

    public string SupplierPageLabel => Paging.Label(SupplierPage, FilteredSuppliers.Count, SupplierPageSize);

    public IReadOnlyList<RestockRow> Restocks => [.. Paging.Slice(_data.Restocks, RestockPage, RestockPageSize).Select(static restock => new RestockRow(restock.Sku, restock.Due.ToString("MMM d", CultureInfo.InvariantCulture), restock.Quantity))];

    public string RestockPageLabel => Paging.Label(RestockPage, _data.Restocks.Count, RestockPageSize);

    public bool HasFeedback => Feedback.Length > 0;

    public void Receive(InventorySnapshot data)
    {
        _data = data;
        Refresh();
    }

    [RelayCommand]
    private void SetCategory(string key)
    {
        Category = key;
        Page = 1;
        Refresh();
    }

    [RelayCommand]
    private void SetLevel(string key)
    {
        Level = Enum.TryParse<StockLevel>(key, out var level) ? level : null;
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
    private void ToggleGrouping()
    {
        IsGrouped = !IsGrouped;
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
    private void Select(string sku)
    {
        SelectedSku = sku;
        Refresh();
    }

    [RelayCommand]
    private void ToggleChecked(string sku)
    {
        if (!CheckedSkus.Remove(sku))
        {
            CheckedSkus.Add(sku);
        }

        Refresh();
    }

    [RelayCommand]
    private void ClearChecked()
    {
        CheckedSkus.Clear();
        Refresh();
    }

    [RelayCommand]
    private async Task ReorderAsync()
    {
        await _source.ReorderAsync([.. CheckedSkus], CancellationToken.None);
        Feedback = string.Create(CultureInfo.InvariantCulture, $"Reordered {CheckedSkus.Count} parts: {string.Join(", ", CheckedSkus.Order(StringComparer.Ordinal))}");
        Refresh();
    }

    [RelayCommand]
    private void ShowTab(string tab)
    {
        Tab = Enum.Parse<InspectorTab>(tab);
        Refresh();
    }

    [RelayCommand]
    private void OpenEditor()
    {
        DraftName = Selected?.Name ?? string.Empty;
        IsEditorOpen = true;
        Refresh();
    }

    [RelayCommand]
    private async Task SaveNameAsync()
    {
        if (SelectedSku is { } sku && DraftName.Length > 0)
        {
            await _source.RenameAsync(sku, DraftName, CancellationToken.None);
            Feedback = "Renamed " + sku + " to " + DraftName;
        }

        IsEditorOpen = false;
        Refresh();
    }

    [RelayCommand]
    private void CloseEditor()
    {
        IsEditorOpen = false;
        Refresh();
    }

    [RelayCommand]
    private void OpenPhoto()
    {
        IsPhotoOpen = true;
        Refresh();
    }

    [RelayCommand]
    private void ClosePhoto()
    {
        IsPhotoOpen = false;
        Refresh();
    }

    [RelayCommand]
    private void ApplySupplierSearch()
    {
        SupplierPage = 1;
        Refresh();
    }

    [RelayCommand]
    private void NextSupplierPage()
    {
        SupplierPage = Paging.Clamp(SupplierPage + 1, FilteredSuppliers.Count, SupplierPageSize);
        Refresh();
    }

    [RelayCommand]
    private void PreviousSupplierPage()
    {
        SupplierPage = Paging.Clamp(SupplierPage - 1, FilteredSuppliers.Count, SupplierPageSize);
        Refresh();
    }

    [RelayCommand]
    private void NextRestockPage()
    {
        RestockPage = Paging.Clamp(RestockPage + 1, _data.Restocks.Count, RestockPageSize);
        Refresh();
    }

    [RelayCommand]
    private void PreviousRestockPage()
    {
        RestockPage = Paging.Clamp(RestockPage - 1, _data.Restocks.Count, RestockPageSize);
        Refresh();
    }

    private ItemRow Row(Item item) => new(item.Sku, item.Name, item.Category, item.Level.ToString(), item.Quantity, item.Sku == SelectedSku, CheckedSkus.Contains(item.Sku));

    private void Refresh() => OnPropertyChanged(string.Empty);
}
