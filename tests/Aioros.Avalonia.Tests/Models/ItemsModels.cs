using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class Basket : ObservableObject
{
    [ObservableProperty]
    public partial string Fruit { get; set; } = "Pear";
}

public sealed partial class Shelf : ObservableObject
{
    public Shelf(int selected, params Item[] items)
    {
        Items = [.. items];
        Selected = Items[selected];
    }

    public ImmutableArray<Item> Items { get; }

    [ObservableProperty]
    public partial Item? Selected { get; set; }
}

public sealed partial class Tabs : ObservableObject
{
    [ObservableProperty]
    public partial int Tab { get; set; }
}

public sealed partial class Ticker : ObservableObject
{
    private int _reads;

    public Ticker(Action<Ticker> realized, params string[] names)
    {
        Ticks = [.. names.Select(name => new Tick(name, () =>
        {
            if (Interlocked.Increment(ref _reads) == 1)
            {
                realized(this);
            }
        }))];
    }

    public ImmutableArray<Tick> Ticks { get; }

    [ObservableProperty]
    public partial string Price { get; set; } = "10";
}

public sealed class Tick(string name, Action read)
{
    public string Name
    {
        get
        {
            read();
            return name;
        }
    }
}

public sealed record Product(string Name, int Stock);

public sealed class Inventory(params Product[] products)
{
    public ImmutableArray<Product> Products { get; } = [.. products];
}

public sealed class SortedInventory
{
    public SortedInventory(string member, System.ComponentModel.ListSortDirection direction, params Product[] products)
    {
        Products = new global::Avalonia.Collections.DataGridCollectionView(products);
        Products.SortDescriptions.Add(global::Avalonia.Collections.DataGridSortDescription.FromPath(member, direction));
        Products.MoveCurrentToPosition(-1);
    }

    public global::Avalonia.Collections.DataGridCollectionView Products { get; }
}

public sealed partial class Paging : ObservableObject
{
    [ObservableProperty]
    public partial int Page { get; set; }

    public int Count { get; init; } = 4;
}

public sealed class Category(string name)
{
    public string Name { get; } = name;
}

public sealed partial class Assignment : ObservableObject
{
    public Assignment(int selected, params Category[] categories)
    {
        Categories = [.. categories];
        Category = Categories[selected];
    }

    public ImmutableArray<Category> Categories { get; }

    [ObservableProperty]
    public partial Category? Category { get; set; }
}

public sealed class SortOrder(string name)
{
    public static SortOrder[] All { get; } = [new("Due date"), new("Title"), new("Priority")];

    public string Name { get; } = name;

    public override string ToString() => Name;
}

public sealed partial class OrderPick(int selected) : ObservableObject
{
    [ObservableProperty]
    public partial SortOrder Order { get; set; } = SortOrder.All[selected];
}

public sealed class Picks(string[] all, params string[] chosen)
{
    public ImmutableArray<string> All { get; } = [.. all];

    public System.Collections.ObjectModel.ObservableCollection<string> Chosen { get; } = [.. chosen];
}

public sealed partial class Leaves(ImmutableArray<Item> items, int index) : ObservableObject
{
    public ImmutableArray<Item> Items { get; } = items;

    [ObservableProperty]
    public partial int Index { get; set; } = index;
}

public abstract record KanbanItem(string Title, string Due, bool Late);

public sealed record KanbanCard(string Title, string Due, bool Late = false) : KanbanItem(Title, Due, Late);

public sealed record KanbanBug(string Title, string Due, bool Late = false) : KanbanItem(Title, Due, Late);

public sealed record KanbanLane(string Title, bool IsDone, IList<KanbanItem> Cards, bool IsOverLimit = false);

public sealed record KanbanBoard(IList<KanbanLane> Lanes);

public sealed record ShelfRow(string Id, string Name);

public sealed partial class LongShelf : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public List<ShelfRow> Rows { get; } = [.. Enumerable.Range(1, 250).Select(static index => new ShelfRow("r" + index.ToString(System.Globalization.CultureInfo.InvariantCulture), "Row " + index.ToString(System.Globalization.CultureInfo.InvariantCulture)))];

    public List<ShelfRow> Few { get; } = [.. Enumerable.Range(1, 40).Select(static index => new ShelfRow("f" + index.ToString(System.Globalization.CultureInfo.InvariantCulture), "Few " + index.ToString(System.Globalization.CultureInfo.InvariantCulture)))];

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial string Added { get; set; } = "nothing";

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Add(ShelfRow row) => Added = "added " + row.Name;
}

public sealed partial class FilledShelf : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private int _reads;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial IReadOnlyList<FilledRow> Rows { get; set; } = [];

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial string Filter { get; set; } = "";

    public int Reads => Volatile.Read(ref _reads);

    public void Read() => Interlocked.Increment(ref _reads);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async Task FillAsync()
    {
        await Task.Yield();
        Volatile.Write(ref _reads, 0);
        Rows = [.. Enumerable.Range(1, 5000).Select(index => new FilledRow(this, "Row " + index.ToString(System.Globalization.CultureInfo.InvariantCulture)))];
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Empty() => Rows = [];
}

public sealed class FilledRow(FilledShelf shelf, string name)
{
    public string Name
    {
        get
        {
            shelf.Read();
            return name;
        }
    }
}

public sealed partial class SeatPick(string code) : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public string Code { get; } = code;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial bool IsSelected { get; set; }
}

public sealed class PickedSeats
{
    public IReadOnlyList<SeatPick> Seats { get; } = [new("1A"), new("1B")];
}
