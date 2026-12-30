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

/// <summary>Cellar's cellar: thirty bottles in a collection view grouped by their style, the first selected, each style a dot's brush.</summary>
public sealed class GroupedRack
{
    private static readonly string[] Styles = ["Red", "White", "Rosé"];

    /// <summary>Thirty bottles a grid lists without a binding, so it writes each row as it lays it out.</summary>
    public static IReadOnlyList<Bottle> Listed { get; } = [.. Enumerable.Range(0, 30).Select(static index => new Bottle($"Bottle {index}", Styles[index * 7 % 3]))];

    public GroupedRack()
    {
        Shown = new DataGridCollectionView(Listed.ToList());
        Shown.GroupDescriptions.Add(new DataGridPathGroupDescription(nameof(Bottle.Style)));
        Selected = (Bottle)Shown[0]!;
    }

    public DataGridCollectionView Shown { get; }

    public Bottle Selected { get; set; }
}

/// <summary>Tumbler's call-out: a customer and a problem, the urgent ones marked by a class bound to a flag.</summary>
public sealed record CallOut(string Customer, string Problem, bool Urgent)
{
    public string Href => $"/job/{Customer.Length}";
}

/// <summary>Tumbler's day of call-outs.</summary>
public sealed class CallOuts
{
    public IReadOnlyList<CallOut> Jobs { get; } = [new("Mr T. Hale", "Locked out, keys left inside", true), new("Ms R. Okafor", "Snapped key in the back door", false)];
}
