using Aioros.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Themes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class ThemeSettingTests
{
    [Fact]
    [Trait("AC", "SSR-496")]
    public void TheWebStartsInTheThemeTheApplicationAsksFor()
    {
        static ServiceProvider Host(string? requested, params string[] args) =>
            AiorosHost.CreateBuilder(args, App() with { RequestedTheme = requested }).Services.BuildServiceProvider();

        static string Visitor(IServiceProvider services, string? cookie)
        {
            var http = new DefaultHttpContext { RequestServices = services };
            if (cookie is not null)
            {
                http.Request.Headers.Cookie = $"{ThemeSwitch.Cookie}={cookie}";
            }

            return ThemeSwitch.Of(http);
        }

        using var dark = Host("dark");
        using var configured = Host("dark", "--Aioros:Theme=light");
        using var unknown = Host("dark", "--Aioros:Theme=sepia");
        using var none = Host(null);

        Assert.Equal(["dark", "light", "dark", "light"], new[] { dark, configured, unknown, none }.Select(static services => services.GetRequiredService<SsrOptions>().Theme));
        Assert.Equal(("dark", "light"), (Visitor(dark, null), Visitor(dark, "light")));
    }

    private static AiorosApp App() => new([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory);
}
