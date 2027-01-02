using Avalonia.Controls;

namespace Aioros.Targets.Desktop.Motion;

/// <summary>The motion a window's pages play as the web plays it: reveals, sweeps, counts, marquees, spotlights and parallaxes.</summary>
internal static class WindowMotion
{
    public static void Attach(Window window, TimeProvider clock)
    {
        Reveals.Attach(window);
        Sweeps.Attach(window);
        Counts.Attach(window, clock);
        Marquees.Attach(window);
        Spotlights.Attach(window);
        Parallaxes.Attach(window);
    }
}
