using Avalonia.Media;
using SkiaSharp;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class DefaultFamilyTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-1001")]
    public async Task TheWebEngineKeepsTheHostsDefaultFamilyAsync()
    {
        var found = await fixture.Host.InvokeAsync(static () =>
        {
            static string Face(string family) => FontManager.Current.TryGetGlyphTypeface(new Typeface(family), out var face) ? face.FamilyName : string.Empty;
            return (
                Platform: SKTypeface.Default.FamilyName,
                Default: FontManager.Current.DefaultFontFamily.Name,
                Faces: (Face(FontFamily.DefaultFontFamilyName), Face("Segoe UI"), Face("DejaVu Sans")));
        }, CancellationToken.None);

        Assert.NotEqual(string.Empty, found.Platform);
        Assert.NotEqual("Inter", found.Default);
        Assert.Equal(found.Platform, found.Default);
        Assert.Equal((found.Platform, found.Platform, "DejaVu Sans"), found.Faces);
    }

    [Fact]
    [Trait("AC", "ENGINE-1002")]
    public void InterIsTheFallbackWhereverAvaloniaWouldFindNoDefaultFamily()
    {
        var cases = new (string? Platform, string[] Families)[]
        {
            (null, []),
            (string.Empty, []),
            (string.Empty, [string.Empty]),
            (string.Empty, ["DejaVu Serif", "DejaVu Sans"]),
            ("DejaVu Sans", []),
            ("DejaVu Sans", ["DejaVu Sans"]),
        };

        Assert.Equal([true, true, true, false, false, false], cases.Select(static entry => Aioros.Avalonia.Hosting.DefaultFonts.OffersNone(entry.Platform, entry.Families)));
    }
}
