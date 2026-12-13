using Avalonia;

namespace Aioros.Platform;

public static class PlatformProfileExtensions
{
    /// <summary>
    /// Configures the app's platform for where it runs, in place of <c>UsePlatformDetect()</c>: Avalonia's own platform
    /// detection plus the rules of <see cref="PlatformProfile.Current"/>.
    /// </summary>
    public static AppBuilder UsePlatformProfile(this AppBuilder builder) => builder.UsePlatformProfile(PlatformProfile.Current);

    public static AppBuilder UsePlatformProfile(this AppBuilder builder, PlatformProfile profile)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(profile);
        builder = builder.UsePlatformDetect();
        if (profile.Rules.Contains(PlatformRules.WaylandBackend))
        {
            builder = builder.UseWaylandWithFallback();
        }

        return builder;
    }

    /// <summary>
    /// Names the app's windows to the window manager: their <c>WM_CLASS</c> on X11 and their <c>app_id</c> on Wayland,
    /// which tiling window managers' rules match on. Avalonia names them after the entry assembly when this is not called.
    /// </summary>
    public static AppBuilder UseWindowClass(this AppBuilder builder, string windowClass)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(windowClass);
        return builder
            .With(new X11PlatformOptions { WmClass = windowClass })
            .With(new WaylandPlatformOptions { AppId = windowClass });
    }
}
