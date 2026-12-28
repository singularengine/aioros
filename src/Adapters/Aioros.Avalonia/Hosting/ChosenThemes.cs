using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The theme a post's code sets on the application (<c>Application.Current.RequestedThemeVariant</c>, a desktop app's
/// theme switch) or on its window (<c>TopLevel.RequestedThemeVariant</c>, the same property added to the top level), which
/// is the visitor's page here (ENGINE-991). Every visitor's page is hosted by one application, and each page's window names its own variant, so
/// while a post runs the application holds the posting visitor's variant, which the code reads as the desktop's reads
/// its own (<c>Application.ActualThemeVariant</c>) and any set of another variant changes; the set is taken as the posting
/// visitor's (the post's own execution context names it), the visitor's variant is held again, and once no post runs the
/// application's own variant is put back (ENGINE-581, ENGINE-974).
/// </summary>
internal static class ChosenThemes
{
    private static readonly AsyncLocal<Choice?> Chosen = new();

    private static int _running;

    private static ThemeVariant? _own;

    private static bool _watching;

    private static bool _holding;

    /// <summary>Starts watching the application's variant for the post on <paramref name="window"/>, the application holding the window's variant while it runs.</summary>
    public static StrongBox<ThemeVariant?>? Watch(Window window)
    {
        if (Application.Current is not { } application)
        {
            return null;
        }

        if (!_watching)
        {
            _watching = true;
            application.PropertyChanged += (_, change) =>
            {
                if (change.Property == Application.RequestedThemeVariantProperty && !_holding && change.NewValue is ThemeVariant set && _running > 0 && Chosen.Value is { } chosen)
                {
                    chosen.Value = set;
                    Hold(application, chosen.Visitor);
                }
            };
        }

        if (_running++ == 0)
        {
            _own = application.RequestedThemeVariant;
        }

        var box = new Choice(window.RequestedThemeVariant == ThemeVariant.Dark ? ThemeVariant.Dark : ThemeVariant.Light, window.RequestedThemeVariant);
        Chosen.Value = box;
        Hold(application, box.Visitor);
        return box;
    }

    /// <summary>The theme the post chose on the application or on its window, the window restyled with it; null when it chose none. The application's variant is put back once no watched post runs.</summary>
    public static string? Taken(Window window, StrongBox<ThemeVariant?>? watched)
    {
        if (watched is null || Application.Current is not { } application)
        {
            return null;
        }

        Chosen.Value = null;
        if (--_running == 0)
        {
            Hold(application, _own);
        }

        if ((watched.Value ?? (watched is Choice { } choice && !Equals(window.RequestedThemeVariant, choice.Window) ? window.RequestedThemeVariant : null)) is not { } chosen)
        {
            return null;
        }

        window.RequestedThemeVariant = chosen == ThemeVariant.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
        PageWindows.Settle(window);
        return chosen == ThemeVariant.Dark ? "dark" : chosen == ThemeVariant.Light ? "light" : "system";
    }

    private static void Hold(Application application, ThemeVariant? variant)
    {
        _holding = true;
        try
        {
            application.RequestedThemeVariant = variant;
        }
        finally
        {
            _holding = false;
        }
    }

    private sealed class Choice(ThemeVariant visitor, ThemeVariant? window) : StrongBox<ThemeVariant?>
    {
        public ThemeVariant Visitor { get; } = visitor;

        /// <summary>The variant the visitor's window held as the post began, which a handler's set on the window changes.</summary>
        public ThemeVariant? Window { get; } = window;
    }
}
