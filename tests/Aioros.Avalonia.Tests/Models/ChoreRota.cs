namespace Aioros.Avalonia.Tests.Models;

public abstract class ChoreNode
{
    public abstract string Title { get; }

    public virtual IReadOnlyList<ChoreNode> Children => [];
}

public sealed class ChoreLeaf(string title) : ChoreNode
{
    public override string Title => title;
}

public sealed class ChoreRoom(string name, IReadOnlyList<ChoreLeaf> chores) : ChoreNode
{
    public override string Title => name;

    public override IReadOnlyList<ChoreNode> Children => chores;
}

public sealed partial class ChoreRota : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public ChoreRota()
    {
        Rooms = [new("Kitchen", [new("Wipe"), new("Recycle")]), new("Bath", [new("Scrub")])];
        Selected = Rooms[0].Children[0];
    }

    public IReadOnlyList<ChoreRoom> Rooms { get; }

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial ChoreNode? Selected { get; set; }
}
