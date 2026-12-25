using System.Runtime.CompilerServices;
using Aioros.Runtime.Handlers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The theme a post's code sets on the application (<c>Application.Current.RequestedThemeVariant</c>, a desktop app's
/// theme switch). Every visitor's page is hosted by one application, and each page's window names its own variant, so
/// while posts that may set it run the application holds a variant of no theme, which any set changes, even to the
/// variant the application's XAML gives; the set is taken as the posting visitor's (the post's own execution context
/// names it), the application is held again, and once no such post runs its variant is put back (ENGINE-581).
/// </summary>
internal static class ChosenThemes
{
    private static readonly ThemeVariant Unset = new("Aioros.Unset", null);

    private static readonly AsyncLocal<StrongBox<ThemeVariant?>?> Chosen = new();

    private static int _running;

    private static ThemeVariant? _own;

    private static bool _watching;

    /// <summary>Starts watching the application's variant for the post, when a page's code handles a field's change; nothing otherwise.</summary>
    public static StrongBox<ThemeVariant?>? Watch()
    {
        if (Application.Current is not { } application || !HandlerSites.All.Any(static site => site.Kind == Events.HandledEvents.Changed))
        {
            return null;
        }

        if (!_watching)
        {
            _watching = true;
            application.PropertyChanged += (_, change) =>
            {
                if (change.Property == Application.RequestedThemeVariantProperty && change.NewValue is ThemeVariant set && set != Unset && _running > 0)
                {
                    Chosen.Value?.Value = set;
                    application.RequestedThemeVariant = Unset;
                }
            };
        }

        if (_running++ == 0)
        {
            _own = application.RequestedThemeVariant;
            application.RequestedThemeVariant = Unset;
        }

        var box = new StrongBox<ThemeVariant?>();
        Chosen.Value = box;
        return box;
    }

    /// <summary>The theme the post chose, its window restyled with it; null when it chose none. The application's variant is put back once no watched post runs.</summary>
    public static string? Taken(Window window, StrongBox<ThemeVariant?>? watched)
    {
        if (watched is null || Application.Current is not { } application)
        {
            return null;
        }

        Chosen.Value = null;
        if (--_running == 0)
        {
            application.RequestedThemeVariant = _own;
        }

        if (watched.Value is not { } chosen)
        {
            return null;
        }

        window.RequestedThemeVariant = chosen == ThemeVariant.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
        PageWindows.Settle(window);
        return chosen == ThemeVariant.Dark ? "dark" : chosen == ThemeVariant.Light ? "light" : "system";
    }
}
