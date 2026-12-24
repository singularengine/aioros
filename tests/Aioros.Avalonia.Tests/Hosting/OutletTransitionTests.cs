using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed partial class OutletTransitionTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-573")]
    public async Task AnOutletThatAsksForAPageTransitionIsWrittenAsTheBoxTheNavigationAnimatesAsync()
    {
        var sliding = await fixture.RenderAsync(EngineFixture.Page("Shell", "Pages/SlideShell/Layout.axaml"), "light", new Brand("Lumen"), new Article("Inbox"));
        var plain = await fixture.RenderAsync(EngineFixture.Page("Shell", "Pages/Shell/Layout.axaml"), "light", new Brand("Lumen"), new Article("Inbox"));

        var body = EngineFixture.Body(sliding, new Brand("Acme"), new Article("Issues"));
        var flat = EngineFixture.Body(plain, new Brand("Acme"), new Article("Issues"));
        var box = Boxed().Match(body);

        Assert.True(sliding.Reusable, sliding.Failure);
        Assert.True(box.Success, body);
        Assert.Contains(">Issues<", box.Value, StringComparison.Ordinal);
        Assert.Matches("\\." + box.Groups[1].Value + "\\{[^}]*view-transition-name:aioros-outlet-0", sliding.Css);
        Assert.Contains("::view-transition-old(aioros-outlet-0),::view-transition-new(aioros-outlet-0){animation:none", sliding.Css, StringComparison.Ordinal);
        Assert.True(plain.Reusable, plain.Failure);
        Assert.DoesNotContain("data-aioros-outlet", flat, StringComparison.Ordinal);
        Assert.DoesNotContain("view-transition-name", plain.Css, StringComparison.Ordinal);
        Assert.Contains("Acme</div><main style=\"display:contents\"><div data-aioros-page style=\"display:contents\"><!--p--><div class=\"k981c9c0a\">Issues</div><!--/p--></div></main>", flat, StringComparison.Ordinal);
    }

    [GeneratedRegex("<div class=\"c (k[0-9a-f]+)\" data-aioros-outlet=\"slide-x 300 linear linear 1\"><div data-aioros-page style=\"display:contents\"><!--p-->.*?<!--/p--></div></div>")]
    private static partial Regex Boxed();
}
