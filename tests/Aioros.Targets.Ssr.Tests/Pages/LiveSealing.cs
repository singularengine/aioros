using Aioros.Runtime.Caching;
using Microsoft.AspNetCore.WebUtilities;

namespace Aioros.Targets.Ssr.Tests.Pages;

internal static class LiveSealing
{
    public static string Sealed(DataVersions versions, string address)
    {
        var query = QueryHelpers.ParseQuery(new Uri(new Uri("https://app.example.test"), address).Query);
        var user = query.TryGetValue("as", out var name) ? "user:" + name : "visitor";
        return query.TryGetValue("keys", out var keys)
            ? address + "&seals=" + string.Join(',', keys.ToString().Split(',').Select(key => versions.Seal(user, key)))
            : address;
    }
}
