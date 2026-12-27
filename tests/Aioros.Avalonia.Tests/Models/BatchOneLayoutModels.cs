namespace Aioros.Avalonia.Tests.Models;

public sealed class Errand(string title)
{
    public string Title => title;
}

public sealed class Aisle(string title, params Errand[] errands)
{
    public string Title => title;

    public IReadOnlyList<Errand> Errands => errands;

    public string Count => $"{errands.Length} chores";
}

public sealed class Errands(params Aisle[] aisles)
{
    public IReadOnlyList<Aisle> Aisles { get; } = aisles;

    public static Errands Flat { get; } = new(new Aisle("Kitchen", new Errand("Wipe the counters"), new Errand("Mop")), new Aisle("Hall", new Errand("Hoover")));
}
