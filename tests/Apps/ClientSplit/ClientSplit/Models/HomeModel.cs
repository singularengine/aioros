namespace ClientSplit.Models;

/// <summary>What the home page's loader reads.</summary>
public sealed record Inventory(int Count);

/// <summary>The orders, called on the server.</summary>
public interface IOrders
{
    /// <summary>The latest order.</summary>
    Task<string> LatestAsync();

    /// <summary>Audits the orders, for auditors only.</summary>
    Task<string> AuditAsync();

    /// <summary>The staff's shift, for the staff only.</summary>
    Task<string> ShiftAsync();
}

/// <summary>The home page's model, which reports what it got from the server.</summary>
public sealed class HomeModel
{
    /// <summary>Creates the model from its data and asks the server for the latest order.</summary>
    public HomeModel(Inventory data, IOrders orders)
    {
        Count = data.Count;
        Latest = ReportAsync(orders);
    }

    /// <summary>How many items the server counted.</summary>
    public int Count { get; }

    /// <summary>The latest order, once the server answered.</summary>
    public Task<string> Latest { get; }

    private async Task<string> ReportAsync(IOrders orders)
    {
        var latest = await orders.LatestAsync().ConfigureAwait(false);
        Console.WriteLine($"CLIENT-SPLIT count={Count} latest={latest}");
        return latest;
    }
}
