using Aioros.Runtime.Rendering;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Themes;

/// <summary>
/// The visitor's form factor, in an app whose XAML uses Avalonia's <c>OnFormFactor</c>, read as Avalonia's browser target
/// reads it: the <c>Sec-CH-UA-Mobile</c> client hint a Chromium browser sends, else the user agent naming a phone or a
/// tablet (<c>Mobi</c>, <c>Android</c>, <c>iPhone</c>, <c>iPad</c>, <c>iPod</c>); a user agent naming <c>SmartTV</c> is a
/// TV; anything else is a desktop. The answer varies by both headers, so a shared cache keeps each apart.
/// </summary>
public static class VisitorFormFactors
{
    /// <summary>The client hint saying whether the browser runs on a phone or a tablet (<c>?1</c>) or not (<c>?0</c>).</summary>
    public const string Hint = "Sec-CH-UA-Mobile";

    private static readonly string[] Handhelds = ["Mobi", "Android", "iPhone", "iPad", "iPod"];

    /// <summary>The visitor's form factor, <see cref="FormFactorKeys.Mobile"/> or <see cref="FormFactorKeys.TV"/>, or null for a desktop or an app that does not ask.</summary>
    public static string? Of(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (http.RequestServices?.GetService(typeof(Hosting.SsrOptions)) is not Hosting.SsrOptions { FormFactors: true })
        {
            return null;
        }

        var agent = http.Request.Headers.UserAgent.ToString();
        if (agent.Contains("SmartTV", StringComparison.OrdinalIgnoreCase))
        {
            return FormFactorKeys.TV;
        }

        var hint = http.Request.Headers[Hint].ToString().Trim();
        var handheld = hint.Length > 0 ? hint == "?1" : Array.Exists(Handhelds, token => agent.Contains(token, StringComparison.Ordinal));
        return handheld ? FormFactorKeys.Mobile : null;
    }

    /// <summary>Adds the headers an answer varies by when the app renders per form factor.</summary>
    public static void Vary(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (http.RequestServices?.GetService(typeof(Hosting.SsrOptions)) is not Hosting.SsrOptions { FormFactors: true })
        {
            return;
        }

        var headers = http.Response.Headers;
        headers.Vary = headers.Vary.Count == 0 ? Hint + ", User-Agent" : headers.Vary + ", " + Hint + ", User-Agent";
    }
}
