using Aioros.Pages;
using ClientSplit.Backend;
using ClientSplit.Models;

namespace ClientSplit.Pages;

/// <summary>The home page's loader, which runs on the server only.</summary>
public sealed class HomeLoader(Stock stock)
{
    /// <summary>Reads the stock.</summary>
    public LoaderResult<Inventory> Load() => LoaderResult.With(new Inventory(stock.Count("LOADER_SECRET_FILTER_218")), "Stock");
}
