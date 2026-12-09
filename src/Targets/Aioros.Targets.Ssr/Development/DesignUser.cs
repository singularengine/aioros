using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Development;

/// <summary>
/// The user a design tool renders a guarded page as: <c>X-Aioros-Design-User: name; role, role</c>, counted only on a
/// request from the tool that started the app.
/// </summary>
public static class DesignUser
{
    public const string Header = "X-Aioros-Design-User";

    internal static void Apply(HttpContext http) => ArgumentNullException.ThrowIfNull(http);
}
