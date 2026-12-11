using System.Reflection;
using Aioros.Platform;
using Avalonia.Threading;

namespace Aioros.Platform.Tests.Profiles;

public sealed class PlatformProfileTests
{
    private static Func<string, string?> Environment(params (string Name, string Value)[] variables) =>
        name => variables.FirstOrDefault(variable => variable.Name == name).Value;

    [Fact]
    [Trait("AC", "PLATFORM-01")]
    public void TheSessionDecidesTheRules()
    {
        var wayland = PlatformProfile.Detect(Environment(("WAYLAND_DISPLAY", "wayland-1"), ("XDG_CURRENT_DESKTOP", "Hyprland")), PlatformOs.Linux);
        var x11 = PlatformProfile.Detect(Environment(("DISPLAY", ":0")), PlatformOs.Linux);
        var forced = PlatformProfile.Detect(Environment(("WAYLAND_DISPLAY", "wayland-1"), ("AIOROS_DESKTOP_X11", "1")), PlatformOs.Linux);
        var windows = PlatformProfile.Detect(Environment(("WAYLAND_DISPLAY", "wayland-1")), PlatformOs.Windows);

        Assert.Equal(PlatformWindowing.Wayland, wayland.Windowing);
        Assert.Equal("Hyprland", wayland.Desktop);
        Assert.Equal([PlatformRules.WaylandBackend], wayland.Rules);
        Assert.Equal(PlatformWindowing.X11, x11.Windowing);
        Assert.Empty(x11.Rules);
        Assert.Equal(PlatformWindowing.X11, forced.Windowing);
        Assert.Empty(forced.Rules);
        Assert.Equal(PlatformWindowing.Native, windows.Windowing);
        Assert.Empty(windows.Rules);
    }

    [Fact]
    [Trait("AC", "PLATFORM-02")]
    public void TheProfileDescribesWhatItDecided()
    {
        var wayland = PlatformProfile.Detect(Environment(("WAYLAND_DISPLAY", "wayland-1"), ("XDG_CURRENT_DESKTOP", "Hyprland")), PlatformOs.Linux);
        var macos = PlatformProfile.Detect(Environment(), PlatformOs.MacOS);

        Assert.Equal("platform: linux wayland (Hyprland) · wayland backend", wayland.Describe());
        Assert.Equal("platform: macos native", macos.Describe());
    }

    [Fact]
    [Trait("AC", "PLATFORM-03")]
    public void TheDispatcherClockFollowsThePlatform()
    {
        var dispatcher = Dispatcher.UIThread;
        var platform = typeof(Dispatcher).GetField("_impl", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dispatcher)!;
        var clock = platform.GetType().GetInterfaces().Select(contract => contract.GetProperty("Now")).First(property => property is not null)!;
        var now = typeof(Dispatcher).GetProperty("Now", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var before = (long)clock.GetValue(platform)!;
        var read = (long)now.GetValue(dispatcher)!;
        var after = (long)clock.GetValue(platform)!;

        Assert.InRange(read, before, after);
    }
}
