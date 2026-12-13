using ClientSplit.Backend;
using ClientSplit.Models;
using ClientSplit.Server;

static partial class AiorosApplication
{
    static partial void Server(WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<Stock>();
        builder.AddServerFunction<IOrders, Orders>("orders");
    }
}
