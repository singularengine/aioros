using Aioros.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class LiveSettingTests
{
    [Fact]
    [Trait("AC", "SSR-467")]
    public void TheLiveWindowAndTheLiveDataLimitAreBounded()
    {
        var options = new SsrOptions { LiveWindow = TimeSpan.FromMilliseconds(250), LiveDataBytes = 2048 };
        var defaults = new SsrOptions();

        var refusals = new[]
        {
            Record.Exception(() => options.LiveWindow = TimeSpan.FromMilliseconds(-1)),
            Record.Exception(() => options.LiveWindow = TimeSpan.FromMilliseconds(1001)),
            Record.Exception(() => options.LiveDataBytes = -1),
            Record.Exception(() => options.LiveDataBytes = (32 * 1024) + 1),
        };
        using var services = AiorosHost.CreateBuilder(["--Aioros:LiveWindow=80", "--Aioros:LiveDataBytes=1024"], App()).Services.BuildServiceProvider();
        var configured = services.GetRequiredService<SsrOptions>();

        Assert.All(refusals, static refusal => Assert.IsType<ArgumentOutOfRangeException>(refusal));
        Assert.Equal((TimeSpan.FromMilliseconds(250), 2048), (options.LiveWindow, options.LiveDataBytes));
        Assert.Equal((TimeSpan.Zero, 4096), (defaults.LiveWindow, defaults.LiveDataBytes));
        Assert.Equal((TimeSpan.FromMilliseconds(80), 1024), (configured.LiveWindow, configured.LiveDataBytes));
    }

    private static AiorosApp App() => new([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory);
}
