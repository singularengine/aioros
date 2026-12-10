using System.Net;
using System.Security.Cryptography;
using System.Text;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Aioros.Targets.Ssr.Development;

/// <summary>What a design request fixes: the theme and the culture, the scenario a design tool names, and where the page's data comes from (<c>source</c>).</summary>
public sealed record DesignRequest(string? Theme, string? Culture, string? Scenario, string? Source = null);

/// <summary>
/// Design requests: a tool shows the same page in several themes and languages side by side by sending
/// <c>X-Aioros-Design: token=…; theme=dark; culture=fr-FR</c>, honoured only from the loopback address with the app's
/// development token, and never in an app that has none, so no request from elsewhere can change how a page is answered.
/// </summary>
public static class DesignRequests
{
    public const string Header = "X-Aioros-Design";

    public static DesignRequest? Of(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (http.Request.Headers[Header].ToString() is not { Length: > 0 } header
            || http.RequestServices?.GetService<SsrOptions>()?.DevelopmentToken is not { Length: > 0 } token
            || http.Connection.RemoteIpAddress is not { } from || !IPAddress.IsLoopback(from))
        {
            return null;
        }

        var values = header.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static part => part.Split('=', 2, StringSplitOptions.TrimEntries))
            .Where(static pair => pair.Length == 2)
            .GroupBy(static pair => pair[0], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(static group => group.Key, static group => group.Last()[1], StringComparer.OrdinalIgnoreCase);
        return values.TryGetValue("token", out var given) && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(token))
            ? new DesignRequest(values.GetValueOrDefault("theme"), values.GetValueOrDefault("culture"), values.GetValueOrDefault("scenario"))
            : null;
    }
}

/// <summary>Puts the design request's culture first among the request's culture providers, so the app's supported cultures still decide.</summary>
internal sealed class DesignCultures : IPostConfigureOptions<RequestLocalizationOptions>
{
    public void PostConfigure(string? name, RequestLocalizationOptions options) =>
        options.RequestCultureProviders.Insert(0, new CustomRequestCultureProvider(static http =>
            Task.FromResult(DesignRequests.Of(http)?.Culture is { Length: > 0 } culture ? new ProviderCultureResult(culture) : null)));
}
