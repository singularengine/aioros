using System.Collections.Immutable;
using System.Globalization;

namespace Dispatch.Data;

public sealed class InMemoryInventory : IInventorySource
{
    private static readonly string[] Categories = ["Filters", "Pumps", "Valves", "Sensors", "Fittings", "Tools"];
    private static readonly string[] Regions = ["North", "South", "East", "West"];

    private ImmutableDictionary<string, string> _names = ImmutableDictionary<string, string>.Empty;

    public Task<InventorySnapshot> LoadAsync(CancellationToken cancellationToken)
    {
        var names = Volatile.Read(ref _names);
        var items = Enumerable.Range(1, 48).Select(index =>
        {
            var sku = string.Create(CultureInfo.InvariantCulture, $"SKU-{index:000}");
            var level = (index % 7) switch { 0 => StockLevel.Out, 3 or 5 => StockLevel.Low, _ => StockLevel.InStock };
            return new Item(sku, names.GetValueOrDefault(sku, string.Create(CultureInfo.InvariantCulture, $"Part {index:000}")), Categories[index % Categories.Length], level, level == StockLevel.Out ? 0 : (index * 7) % 90 + 1, string.Create(CultureInfo.InvariantCulture, $"Aisle {index % 9 + 1}"), string.Create(CultureInfo.InvariantCulture, $"SUP-{index % 23 + 1:00}"));
        }).ToList();
        var suppliers = Enumerable.Range(1, 23).Select(index => new Supplier(string.Create(CultureInfo.InvariantCulture, $"SUP-{index:00}"), string.Create(CultureInfo.InvariantCulture, $"Supplier {index:00}"), Regions[index % Regions.Length], index % 12 + 2)).ToList();
        var restocks = Enumerable.Range(1, 17).Select(index => new Restock(string.Create(CultureInfo.InvariantCulture, $"SKU-{index * 2:000}"), new DateOnly(2026, 12, 1).AddDays(index), index * 5)).ToList();
        return Task.FromResult(new InventorySnapshot(items, suppliers, restocks));
    }

    public Task RenameAsync(string sku, string name, CancellationToken cancellationToken)
    {
        ImmutableInterlocked.AddOrUpdate(ref _names, sku, name, (_, _) => name);
        return Task.CompletedTask;
    }

    public Task ReorderAsync(IReadOnlyCollection<string> skus, CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class InMemoryOrders : IOrderSource
{
    private static readonly string[] Customers = ["Harbor Cafe", "Pine Dental", "Kiln Bakery", "Atlas Gym", "Delta Motel", "Quarry Labs", "Cedar School", "Nimbus Hotel"];

    private ImmutableDictionary<int, ImmutableList<OrderEvent>> _notes = ImmutableDictionary<int, ImmutableList<OrderEvent>>.Empty;
    private ImmutableHashSet<int> _cancelled = [];

    public Task<IReadOnlyList<Order>> ListAsync(CancellationToken cancellationToken)
    {
        var cancelled = Volatile.Read(ref _cancelled);
        IReadOnlyList<Order> orders = [.. Enumerable.Range(1001, 64).Select(number => Make(number, cancelled))];
        return Task.FromResult(orders);
    }

    public Task<Order?> FindAsync(int number, CancellationToken cancellationToken) =>
        Task.FromResult(number is >= 1001 and <= 1064 ? Make(number, Volatile.Read(ref _cancelled)) : null);

    public Task<IReadOnlyList<OrderEvent>> TimelineAsync(int number, CancellationToken cancellationToken)
    {
        var start = new DateTimeOffset(2026, 11, 1, 8, 0, 0, TimeSpan.Zero).AddDays(number % 20);
        IReadOnlyList<OrderEvent> events =
        [
            .. Enumerable.Range(0, 14).Select(step => new OrderEvent(start.AddHours(step * 3), string.Create(CultureInfo.InvariantCulture, $"Step {step + 1} of order {number}"))),
            .. Volatile.Read(ref _notes).GetValueOrDefault(number, []),
        ];
        return Task.FromResult(events);
    }

    public Task AddNoteAsync(int number, string text, CancellationToken cancellationToken)
    {
        var note = new OrderEvent(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero), text);
        ImmutableInterlocked.AddOrUpdate(ref _notes, number, [note], (_, notes) => notes.Add(note));
        return Task.CompletedTask;
    }

    public Task CancelAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken)
    {
        ImmutableInterlocked.Update(ref _cancelled, set => set.Union(numbers));
        return Task.CompletedTask;
    }

    private static Order Make(int number, ImmutableHashSet<int> cancelled) => new(
        number,
        Customers[number % Customers.Length],
        cancelled.Contains(number) ? OrderStatus.Cancelled : (OrderStatus)(number % 4),
        (Priority)(number % 4),
        new DateOnly(2026, 11, 1).AddDays(number % 30),
        string.Create(CultureInfo.InvariantCulture, $"{number % 90 + 10} Market Street"),
        number % 3 == 0 ? null : string.Create(CultureInfo.InvariantCulture, $"T{number % 12:00}"),
        (number % 17) * 42.5m + 80m);
}

public sealed class InMemoryTechnicians : ITechnicianSource
{
    private static readonly string[] Names = ["Ada", "Bea", "Cal", "Dee", "Eli", "Fay", "Gus", "Hal", "Ivy", "Jon", "Kai", "Lea", "Max", "Ned", "Oda", "Pia", "Quin", "Rex", "Sol", "Tia", "Uma", "Vic", "Wes", "Xia", "Yan", "Zed"];
    private static readonly string[] Skills = ["Plumbing", "Electrical", "HVAC", "Appliances"];

    public static Guid IdOf(int index) => new(index, 0, 0, [0, 0, 0, 0, 0, 0, 0, 1]);

    public Task<IReadOnlyList<Technician>> ListAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Technician> list = [.. Names.Select((name, index) => new Technician(IdOf(index + 1), name, Skills[index % Skills.Length], index % 5 != 4, index % 6, string.Create(CultureInfo.InvariantCulture, $"Zone {index % 4 + 1}")))];
        return Task.FromResult(list);
    }

    public Task<IReadOnlyList<Shift>> ShiftsAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Shift> shifts = [.. Enumerable.Range(1, Names.Length).SelectMany(index => Enumerable.Range(1, 5).Select(day => new Shift(IdOf(index), (DayOfWeek)day, new TimeOnly(7 + index % 3, 0), new TimeOnly(15 + index % 3, 30))))];
        return Task.FromResult(shifts);
    }

    public Task AssignAsync(Guid technician, int order, CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class InMemoryReports : IReportSource
{
    private static readonly string[] Regions = ["North", "South", "East", "West"];
    private static readonly string[] Categories = ["Install", "Repair", "Inspection"];

    public Task<IReadOnlyList<ReportRow>> RowsAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ReportRow> rows = [.. Enumerable.Range(0, 90).Select(day => new ReportRow(Regions[day % Regions.Length], Categories[day % Categories.Length], new DateOnly(2026, 9, 1).AddDays(day), day % 13 + 2, (day % 13 + 2) * 118.5m))];
        return Task.FromResult(rows);
    }
}

public sealed class InMemoryOverview : IOverviewSource
{
    public Task<OverviewSnapshot> LoadAsync(CancellationToken cancellationToken)
    {
        string[] regions = ["North", "South", "East", "West"];
        var start = new DateTimeOffset(2026, 12, 1, 7, 0, 0, TimeSpan.Zero);
        return Task.FromResult(new OverviewSnapshot(
            regions,
            [new Kpi("Open orders", "41", "+3"), new Kpi("Technicians on duty", "21", "-1"), new Kpi("First-time fix", "87%", "+2%")],
            [.. Enumerable.Range(0, 30).Select(step => new Activity(start.AddMinutes(step * 17), regions[step % regions.Length], string.Create(CultureInfo.InvariantCulture, $"Event {step + 1}")))],
            "The winter schedule starts on Monday."));
    }
}
