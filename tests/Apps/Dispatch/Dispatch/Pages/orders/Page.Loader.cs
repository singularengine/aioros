using Aioros.Pages;
using Dispatch.Data;

namespace Dispatch.Pages.Orders;

public sealed class OrdersLoader(IOrderSource source)
{
    public async Task<LoaderResult<IReadOnlyList<Order>>> LoadAsync(CancellationToken cancellationToken) =>
        LoaderResult.With(await source.ListAsync(cancellationToken), "Orders · Dispatch");
}
