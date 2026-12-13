using System.Reflection;
using Aioros.Platform;
using Avalonia;

namespace Aioros.Platform.Tests.Profiles;

public sealed class WindowClassTests
{
    [Fact]
    [Trait("AC", "PLATFORM-04")]
    public void TheWindowClassNamesTheAppToTheWindowManager()
    {
        var blank = Assert.Throws<ArgumentException>(() => AppBuilder.Configure<Application>().UseWindowClass(" "));

        AppBuilder.Configure<Application>()
            .UseRuntimePlatformSubsystem(static () => { }, "test")
            .UseTextShapingSubsystem(static () => { }, "test")
            .UseRenderingSubsystem(static () => { }, "test")
            .UseWindowingSubsystem(static () => { }, "test")
            .UseWindowClass("shop")
            .SetupWithoutStarting();

        Assert.Equal("windowClass", blank.ParamName);
        Assert.Equal("shop", Registered<X11PlatformOptions>()?.WmClass);
        Assert.Equal("shop", Registered<WaylandPlatformOptions>()?.AppId);
    }

    private static T? Registered<T>()
        where T : class
    {
        var locator = typeof(AvaloniaLocator).GetProperty("Current", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(null)!;
        return locator.GetType().GetMethod("GetService", [typeof(Type)])!.Invoke(locator, [typeof(T)]) as T;
    }
}
