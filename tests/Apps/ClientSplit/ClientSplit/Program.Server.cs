using ClientSplit.Backend;
using ClientSplit.Models;
using ClientSplit.Server;
using Microsoft.AspNetCore.Authentication.Cookies;

static partial class AiorosApplication
{
    static partial void Server(WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<Stock>();
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        builder.Services.AddAuthorization();
        builder.AddServerFunction<IOrders, Orders>("orders");
    }
}
