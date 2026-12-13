using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.FileProviders;

namespace Aioros.Hosting;

/// <summary>
/// Layers <see cref="AiorosHost.ClientSettingsFile"/> over the app's <c>appsettings</c> files and under the sources added
/// after them (user secrets, the environment, the command line) in the installed client, as
/// <c>appsettings.{Environment}.json</c> is layered; the website and the app running its server in process do not read it.
/// </summary>
internal static class ClientSettings
{
    public static void Add(WebApplicationBuilder builder, AiorosMode mode)
    {
        if (mode.Role != AiorosRole.Client)
        {
            return;
        }

        var sources = ((IConfigurationBuilder)builder.Configuration).Sources;
        var last = sources.Select(static (source, index) => (Source: source, Index: index))
            .LastOrDefault(static found => found.Source is JsonConfigurationSource { Path: { } path } && path.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase));
        sources.Insert(last.Source is null ? 0 : last.Index + 1, new JsonConfigurationSource
        {
            Path = AiorosHost.ClientSettingsFile,
            Optional = true,
            ReloadOnChange = false,
            FileProvider = new PhysicalFileProvider(builder.Environment.ContentRootPath),
        });
    }
}
