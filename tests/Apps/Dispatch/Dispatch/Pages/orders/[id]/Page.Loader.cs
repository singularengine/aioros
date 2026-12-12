using Aioros.Pages;
using Dispatch.Data;
using Dispatch.Modules.Orders;

namespace Dispatch.Pages.Orders;

public sealed class OrderDetailLoader(IOrderSource source)
{
    public async Task<LoaderResult<OrderDetailData>> LoadAsync(int id, CancellationToken cancellationToken) =>
        await source.FindAsync(id, cancellationToken) is { } order
            ? LoaderResult.With(new OrderDetailData(order, await source.TimelineAsync(id, cancellationToken)), "Order · Dispatch")
            : LoaderResult.NotFound();
}
