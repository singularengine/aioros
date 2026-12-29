using Avalonia.Collections;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>Cellar's wine grid: hires in a collection view grouped by the days until they are due back, the first selected.</summary>
public sealed class GroupedHires
{
    public GroupedHires()
    {
        Shown = new DataGridCollectionView(LabHires.All.ToList());
        Shown.GroupDescriptions.Add(new DataGridPathGroupDescription(nameof(LabRental.Due)));
        Selected = LabHires.All[0];
    }

    public DataGridCollectionView Shown { get; }

    public LabRental? Selected { get; set; }
}
