using Aioros.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Microsoft.AspNetCore.Builder;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class WindowClassSettingTests
{
    [Fact]
    [Trait("AC", "DESKTOP-111")]
    public void TheAppNamesItsWindowClass()
    {
        var app = new AiorosApp([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory);
        var assembly = typeof(DesktopFixture).Assembly.GetName().Name;

        var coded = AiorosHost.CreateBuilder(["--Aioros:WindowClass=configured"], app).DesktopWindowClass("shop");
        var configured = AiorosHost.CreateBuilder(["--Aioros:WindowClass=shop"], app);
        var blank = AiorosHost.CreateBuilder(["--Aioros:WindowClass= "], app);
        var none = AiorosHost.CreateBuilder([], app);

        Assert.Equal(
            ["shop", "shop", assembly, assembly],
            new[] { coded, configured, blank, none }.Select(builder => AiorosHost.WindowClass(builder.Configuration, app)));
        Assert.Throws<ArgumentException>(() => none.DesktopWindowClass(" "));
        Assert.Throws<ArgumentException>(() => none.DesktopWindowClass(string.Empty));
    }
}
