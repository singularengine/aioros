using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Development;

/// <summary>
/// Whether a development request comes from the tool that started the app: from the loopback address under a loopback host
/// name (<see cref="Local"/>), with the token the
/// tool gave the app (<c>Aioros:DevelopmentToken</c>) in <see cref="DevelopmentBuild.TokenHeader"/>; never when the app has none.
/// </summary>
internal static class ToolRequests
{
    public static bool FromTool(HttpContext http, string? token) =>
        token is { Length: > 0 }
        && Local(http)
        && http.Request.Headers[DevelopmentBuild.TokenHeader].ToString() is { Length: > 0 } given
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(token));

    /// <summary>
    /// Whether a request comes from the loopback address under a loopback host name: <c>localhost</c>, a <c>.localhost</c>
    /// name or an IP address, so a page another site rebinds to the loopback address, which keeps its own host name, never
    /// reaches the tool's surfaces (DESIGN-33, as Vite after CVE-2025-24010).
    /// </summary>
    public static bool Local(HttpContext http) =>
        http.Connection.RemoteIpAddress is { } from && IPAddress.IsLoopback(from)
        && http.Request.Host.Host is { Length: > 0 } host
        && (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) || IPAddress.TryParse(host.Trim('[', ']'), out _));
}
