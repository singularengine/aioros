using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace Aioros.Hosting;

/// <summary>
/// The address a website in development listens on when nothing names one: <c>ASPNETCORE_URLS</c>, <c>--urls</c>, a launch
/// profile's <c>applicationUrl</c>, <c>Urls</c> in its settings, <c>ASPNETCORE_HTTP_PORTS</c> or Kestrel's endpoints all
/// win over it, as <c>next dev</c> listens on 3000 unless <c>PORT</c> names another. The template's launch profile names
/// no address, so the environment chooses it.
/// </summary>
public static class DevelopmentAddress
{
    /// <summary>The port, the one <c>aioros dev</c> takes without a launch profile.</summary>
    public const int Port = 3000;

    /// <summary>The address, <c>http://localhost:3000</c>.</summary>
    public static string Url { get; } = new UriBuilder(Uri.UriSchemeHttp, "localhost", Port).Uri.GetLeftPart(UriPartial.Authority);

    internal static void Add(WebApplicationBuilder builder, bool development)
    {
        if (development && !Addressed(builder.Configuration))
        {
            builder.WebHost.UseSetting("urls", Url);
        }
    }

    private static bool Addressed(ConfigurationManager configuration) =>
        !string.IsNullOrWhiteSpace(configuration["urls"]) || !string.IsNullOrWhiteSpace(configuration["http_ports"])
        || !string.IsNullOrWhiteSpace(configuration["https_ports"]) || configuration.GetSection("Kestrel:Endpoints").Exists();
}
