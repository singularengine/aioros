using System.Collections.Immutable;
using System.Net;
using System.Text.RegularExpressions;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Hosting;

/// <summary>Posts a page's form as a browser without the script does, from the page's HTML.</summary>
internal static partial class PressedForms
{
    /// <summary>The form a browser posts from a page when the button showing <paramref name="press"/> is pressed: every input's value, checked boxes only, and the button.</summary>
    public static ImmutableDictionary<string, string> Press(string html, string press)
    {
        var form = Inputs().Matches(html).Select(static input => input.Value)
            .Where(static input => Named().Match(input).Groups[1].Value is { Length: > 0 } name && name != PlanForms.ButtonField && !Unchecked().IsMatch(input))
            .GroupBy(static input => Named().Match(input).Groups[1].Value, StringComparer.Ordinal)
            .ToImmutableDictionary(static group => group.Key, static group => WebUtility.HtmlDecode(Valued().Match(group.First()).Groups[1].Value), StringComparer.Ordinal);
        var button = Buttons().Matches(html).FirstOrDefault(match => WebUtility.HtmlDecode(Tags().Replace(match.Groups["content"].Value, string.Empty)).Trim() == press);
        Assert.True(button is not null, $"no button {press}");
        return form.SetItem(PlanForms.ButtonField, WebUtility.HtmlDecode(button.Groups["value"].Value));
    }

    /// <summary>Keeps the visitor cookie an answer gives, so <paramref name="client"/>'s next posts carry it as a browser does.</summary>
    public static void Remember(HttpResponseMessage answer, HttpClient client)
    {
        if (answer.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Select(static cookie => VisitorCookie().Match(cookie)).FirstOrDefault(static match => match.Success) is { } issued)
        {
            client.DefaultRequestHeaders.Remove("Cookie");
            client.DefaultRequestHeaders.Add("Cookie", issued.Value);
        }
    }

    [GeneratedRegex("aioros-visitor=[0-9a-f]{32}")]
    private static partial Regex VisitorCookie();

    [GeneratedRegex("<input\\b[^>]*>")]
    private static partial Regex Inputs();

    [GeneratedRegex("\\bname=\"([^\"]*)\"")]
    private static partial Regex Named();

    [GeneratedRegex("\\bvalue=\"([^\"]*)\"")]
    private static partial Regex Valued();

    [GeneratedRegex("type=\"(?:checkbox|radio)\"(?![^>]*\\bchecked)")]
    private static partial Regex Unchecked();

    [GeneratedRegex("<button\\b[^>]*?name=\"_btn\"[^>]*?value=\"(?<value>[^\"]*)\"[^>]*>(?<content>.*?)</button>", RegexOptions.Singleline)]
    private static partial Regex Buttons();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();
}
