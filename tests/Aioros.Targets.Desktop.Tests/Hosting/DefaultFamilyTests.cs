using Aioros.Targets.Desktop.Tests.Navigation;
using Avalonia.Media;
using SkiaSharp;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class DefaultFamilyTests(DesktopFixture fixture)
{
    [Fact]
    [Trait("AC", "DESKTOP-166")]
    public async Task TheDesktopKeepsThePlatformsDefaultFamilyAsync()
    {
        var (family, platform) = await fixture.Host.InvokeAsync(static () => (FontManager.Current.DefaultFontFamily.Name, SKTypeface.Default.FamilyName), CancellationToken.None);

        Assert.NotEqual(string.Empty, platform);
        Assert.Equal(platform, family);
        Assert.NotEqual("Inter", family);
    }
}
