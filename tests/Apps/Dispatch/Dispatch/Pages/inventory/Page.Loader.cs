using Aioros.Pages;
using Dispatch.Data;

namespace Dispatch.Pages.Inventory;

public sealed class InventoryLoader(IInventorySource source)
{
    public async Task<LoaderResult<InventorySnapshot>> LoadAsync(CancellationToken cancellationToken) =>
        LoaderResult.With(await source.LoadAsync(cancellationToken), "Inventory · Dispatch");
}
