using Aioros.Navigation;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Pages;
using Aioros.Targets.Ssr.Functions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Hosting;

/// <summary>What the host registers for its role before the website's services.</summary>
internal static class RoleServices
{
    /// <summary>
    /// Refuses a client build anywhere but the installed client, and registers the desktop's services; whether the app runs
    /// on the desktop, where the website's services are not needed.
    /// </summary>
    public static bool Add(WebApplicationBuilder builder, AiorosApp app, AiorosMode mode)
    {
        if (app.ClientBuild && mode.Role != AiorosRole.Client)
        {
            throw new InvalidOperationException(
                $"This app was built as a client of a remote server (AiorosClientBuild), without its server files and references, so it cannot run {(mode.Desktop ? "with its server in process" : "as the website")}: it runs only as the installed client. "
                + "Set Aioros:Server to the server's origin (the baked one is ignored in Development), or build without AiorosServer for an app that runs its server in process.");
        }

        if (!mode.Desktop)
        {
            return false;
        }

        var services = builder.Services;
        services.AddPageNavigator();
        services.AddSingleton<Microsoft.AspNetCore.Hosting.Server.IServer, NoServer>();
        AvaloniaEngine.AddDesktop(services);
        services.AddRemoteLoaderResults(mode.Server);
        services.AddServerFunctionClients(app.Functions, mode.Server);
        services.AddDataKeys();
        return true;
    }
}
