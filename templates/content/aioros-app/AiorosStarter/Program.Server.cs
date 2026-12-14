using AiorosStarter.Models;
using AiorosStarter.Server;

static partial class AiorosApplication
{
    static partial void Server(WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<ClickCounter>();
        builder.AddServerFunction<IClickFunctions, ClickFunctions>("clicks");
    }
}
