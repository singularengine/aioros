using System.Text.RegularExpressions;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed partial class FormFactorTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-840")]
    public async Task OnFormFactorIsAnsweredForTheVisitorsFormFactorAsync()
    {
        var page = EngineFixture.Page("FormFactored");
        async Task<string> SizesAsync(string key)
        {
            var compiled = await fixture.RenderAsync(page, key, [null]);
            var body = EngineFixture.Body(compiled, [null]);
            string Size(string text) =>
                Regex.Match(compiled.Css, "\\." + Regex.Match(body, "class=\"([^\"]*\\s)?(k[0-9a-f]+)\"[^>]*>" + text + "<").Groups[2].Value + "\\{[^}]*font-size:([0-9.]+)px").Groups[1].Value;
            return Size("Word") + " " + Size("Meaning");
        }

        var sizes = new List<string>();
        foreach (var key in (string[])["light", "light.mobile", "light.tv", "light", "dark.mobile"])
        {
            sizes.Add(await SizesAsync(key));
        }

        var dark = await fixture.RenderAsync(page, "dark.mobile", [null]);

        Assert.Equal(["68 40", "44 28", "90 40", "68 40", "44 28"], sizes);
        Assert.Contains("color-scheme:dark", dark.Css.Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }
}
