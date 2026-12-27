using Aioros.Markup;
using System.Collections.Immutable;
using Aioros.Avalonia.Controls;
using Aioros.Pages;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Styling;

namespace Aioros.Targets.Desktop.Navigation;

/// <summary>What the navigator reads from a path and writes onto the shown page's links and theme.</summary>
internal static class DesktopRequests
{
    /// <summary>
    /// Whether a link is a path on the app: it starts with one slash, and holds no backslash or control character, so it
    /// is never a host a browser would read in it (<c>//host</c>, <c>/\host</c>), as ASP.NET Core's <c>IsLocalUrl</c>.
    /// </summary>
    public static bool IsLocal(string href) =>
        href.StartsWith('/') && !href.StartsWith("//", StringComparison.Ordinal) && !href.Contains('\\', StringComparison.Ordinal) && !href.Any(char.IsControl);

    public static ImmutableDictionary<string, string> Query(string query) =>
        query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .GroupBy(pair => Unescape(pair[0]), StringComparer.OrdinalIgnoreCase)
            .ToImmutableDictionary(group => group.Key, group => string.Join(',', group.Select(pair => pair.Length > 1 ? Unescape(pair[1]) : string.Empty)), StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether a shared layout's own route values (its folders' parameters) are the same in both requests.</summary>
    public static bool SameValues(string layout, PageRequest before, PageRequest after) =>
        layout.Split('/').Where(static folder => folder.StartsWith('[') && folder.EndsWith(']'))
            .Select(static folder => folder.Trim('[', ']').TrimStart('.').Split(':')[0])
            .All(name => before.RouteValues.GetValueOrDefault(name) == after.RouteValues.GetValueOrDefault(name));

    /// <summary>Switches the theme of <paramref name="window"/> alone when given (a renderer's view), otherwise the application's.</summary>
    public static void SwitchTheme(string name, TopLevel? window = null)
    {
        if (window is not null)
        {
            window.RequestedThemeVariant = Variant(name, window.ActualThemeVariant);
            return;
        }

        if (Application.Current is { } application)
        {
            application.RequestedThemeVariant = Variant(name, application.ActualThemeVariant);
        }
    }

    /// <summary>The theme a name asks for: <c>dark</c>, <c>light</c>, <c>system</c>, or otherwise the other one than <paramref name="current"/>.</summary>
    private static bool _watching;

    public static ThemeVariant Variant(string name, ThemeVariant current) => name switch
    {
        "dark" => ThemeVariant.Dark,
        "light" => ThemeVariant.Light,
        "system" => ThemeVariant.Default,
        _ => current == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark,
    };

    public static void MarkCurrent(Control? root, string route)
    {
        if (root is null)
        {
            return;
        }

        foreach (var link in root.GetLogicalDescendants().OfType<Control>().Prepend(root).Where(control => Web.GetHref(control) is not null))
        {
            ((IPseudoClasses)link.Classes).Set(":current", Runtime.Rendering.CurrentNode.IsCurrent(route, Web.GetHref(link), Web.GetExact(link), Web.GetExactQuery(link)));
        }
    }

    /// <summary>
    /// Keeps relative links in the window and hides "open in the desktop app" links, since the window is the app; a link a
    /// template builds later (a tab's <c>ContentTemplate</c>, a list's items) is kept inside as its <c>NavigateUri</c> is set,
    /// by a class handler that sees every hyperlink button (DESKTOP-159).
    /// </summary>
    public static void KeepLinksInside(Control root)
    {
        if (!_watching)
        {
            _watching = true;
            HyperlinkButton.NavigateUriProperty.Changed.AddClassHandler<HyperlinkButton>(static (link, change) =>
            {
                if (change.NewValue is Uri { IsAbsoluteUri: false } relative)
                {
                    Web.SetHref(link, relative.OriginalString);
                    link.SetCurrentValue(HyperlinkButton.NavigateUriProperty, null);
                }
            });
        }

        foreach (var opener in root.GetLogicalDescendants().OfType<Control>().Prepend(root).Where(Web.GetOpenInApp))
        {
            opener.IsVisible = false;
        }

        foreach (var link in root.GetLogicalDescendants().OfType<HyperlinkButton>().Where(link => link.NavigateUri is { IsAbsoluteUri: false }))
        {
            Web.SetHref(link, link.NavigateUri!.OriginalString);
            link.SetCurrentValue(HyperlinkButton.NavigateUriProperty, null);
        }
    }

    private static string Unescape(string text) => Uri.UnescapeDataString(text.Replace('+', ' '));
}
