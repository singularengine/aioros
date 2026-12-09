using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Development;

/// <summary>
/// Whether a development request comes from the tool that started the app: from the loopback address, with the token the
/// tool gave the app (<c>Aioros:DevelopmentToken</c>) in <see cref="DevelopmentBuild.TokenHeader"/>; never when the app has none.
/// </summary>
internal static class ToolRequests
{
    public static bool FromTool(HttpContext http, string? token) =>
        token is { Length: > 0 }
        && http.Connection.RemoteIpAddress is { } from && IPAddress.IsLoopback(from)
        && http.Request.Headers[DevelopmentBuild.TokenHeader].ToString() is { Length: > 0 } given
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(token));
}
