using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class GridItem(string name, string raw, string group, bool noted = false) : ObservableObject
{
    [ObservableProperty]
    public partial string Name { get; set; } = name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Shown))]
    public partial string Raw { get; set; } = raw;

    public string Shown => int.TryParse(Raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number.ToString("N0", CultureInfo.InvariantCulture) : Raw;

    public string Group { get; } = group;

    public bool Noted { get; } = noted;
}

public sealed partial class GridShelf : ObservableObject
{
    public GridShelf() => Grouped = new DataGridCollectionView(Items) { GroupDescriptions = { new DataGridPathGroupDescription(nameof(GridItem.Group)) } };

    public ObservableCollection<GridItem> Items { get; } =
    [
        new("Pens", "1200", "Desk", noted: true),
        new("Ink", "3", "Desk"),
        new("Paper", "500", "Print", noted: true),
        new("Clips", "12", "Desk"),
        new("Glue", "7", "Print"),
    ];

    public DataGridCollectionView Grouped { get; }

    public List<GridItem> Many { get; } = [.. Enumerable.Range(1, 60).Select(static index => new GridItem("Item " + index.ToString(CultureInfo.InvariantCulture), index.ToString(CultureInfo.InvariantCulture), "Long"))];

    [ObservableProperty]
    public partial GridItem? Selected { get; set; }

    [ObservableProperty]
    public partial int Index { get; set; } = -1;

    [ObservableProperty]
    public partial string Log { get; set; } = string.Empty;

    [RelayCommand]
    private void Remove(GridItem item) => Log += "removed " + item.Name + ";";
}

public sealed partial class LongGrid : ObservableObject
{
    public List<ShelfRow> Rows { get; } = [.. Enumerable.Range(1, 250).Select(static index => new ShelfRow("r" + index.ToString(CultureInfo.InvariantCulture), "Row " + index.ToString(CultureInfo.InvariantCulture)))];

    public List<ShelfRow> Few { get; } = [.. Enumerable.Range(1, 40).Select(static index => new ShelfRow("f" + index.ToString(CultureInfo.InvariantCulture), "Few " + index.ToString(CultureInfo.InvariantCulture)))];

    [ObservableProperty]
    public partial int Selected { get; set; } = -1;
}

public sealed class Heavy(int count)
{
    public List<string> Lines { get; } = [.. Enumerable.Range(0, count).Select(static index => new string('x', 1000) + index.ToString(CultureInfo.InvariantCulture))];
}

/// <summary>A sheet's row whose cells its templates read by index, as the lab's Gridlock binds <c>Cells[0].Raw</c>.</summary>
public sealed class GridLine(params GridItem[] cells)
{
    public IReadOnlyList<GridItem> Cells { get; } = cells;
}

public sealed class GridSheet
{
    public ObservableCollection<GridLine> Rows { get; } = [new(new GridItem("A1", "1200", "Desk")), new(new GridItem("A2", "3", "Desk"))];
}

public sealed record CellarWine(string Name, string Country, string Style);

public sealed partial class CellarRack : ObservableObject
{
    private readonly List<CellarWine> _rows =
    [
        new("Pierres", "France", "White"), new("Margaux", "France", "Red"), new("Barolo", "Italy", "Red"),
        new("Vermentino", "Italy", "White"), new("Rioja", "Spain", "Red"), new("Albarino", "Spain", "White"),
    ];

    public CellarRack()
        : this("Pierres")
    {
    }

    public CellarRack(string selected)
    {
        Wines = new DataGridCollectionView(_rows) { Filter = Matches };
        Wines.GroupDescriptions.Add(new DataGridPathGroupDescription(nameof(CellarWine.Country)));
        Selected = _rows.Find(row => row.Name == selected);
    }

    public IReadOnlyList<string> Styles { get; } = ["All", "Red", "White"];

    public DataGridCollectionView Wines { get; }

    [ObservableProperty]
    public partial string StyleFilter { get; set; } = "All";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    public partial CellarWine? Selected { get; set; }

    public bool HasSelection => Selected is not null;

    public bool Reselects { get; init; } = true;

    partial void OnStyleFilterChanged(string value)
    {
        Wines.Refresh();
        if (Reselects && Selected is not null && !Matches(Selected))
        {
            Selected = _rows.FirstOrDefault(Matches);
        }
    }

    private bool Matches(object item) => item is CellarWine row && (StyleFilter == "All" || row.Style == StyleFilter);
}
