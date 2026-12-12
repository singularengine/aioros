namespace Dispatch.Data;

public enum StockLevel
{
    InStock,
    Low,
    Out,
}

public sealed record Item(string Sku, string Name, string Category, StockLevel Level, int Quantity, string Location, string SupplierId);

public sealed record Supplier(string Id, string Name, string Region, int LeadDays);

public sealed record Restock(string Sku, DateOnly Due, int Quantity);

public sealed record InventorySnapshot(IReadOnlyList<Item> Items, IReadOnlyList<Supplier> Suppliers, IReadOnlyList<Restock> Restocks);

public interface IInventorySource
{
    Task<InventorySnapshot> LoadAsync(CancellationToken cancellationToken);

    Task RenameAsync(string sku, string name, CancellationToken cancellationToken);

    Task ReorderAsync(IReadOnlyCollection<string> skus, CancellationToken cancellationToken);
}
