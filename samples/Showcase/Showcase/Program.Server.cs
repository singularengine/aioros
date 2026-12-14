using Showcase.Board;
using Showcase.Games;
using Showcase.Models;

static partial class AiorosApplication
{
    static partial void Server(WebApplicationBuilder builder)
    {
        builder.AddServerFunction<IFinanceFunctions, FinanceFunctions>();
        builder.Services.AddSingleton<CustomerStore>();
        builder.AddServerFunction<ICustomerFunctions, CustomerFunctions>("customers");
        builder.Services.AddSingleton<Market>().AddHostedService<MarketFeed>();
        builder.Services.AddSingleton<BoardStore>();
        builder.AddServerFunction<IBoardFunctions, BoardFunctions>();
        builder.AddGamesServer();
    }

    static partial void Server(WebApplication app) => app.MapGameArt().UseServedThreads();
}
