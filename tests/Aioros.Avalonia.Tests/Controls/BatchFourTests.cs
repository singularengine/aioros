using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the lab's control batch 4 found: Pitch, Bib, Shed, Ladder, Rinse, Allot, Cipher, Platen, Catch.</summary>
public sealed class BatchFourTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "BUTTONS-337")]
    public async Task AToggleWhoseClickThePagesCodeHandlesPostsItsPressAsync()
    {
        var page = Hosting.PageServer.Page("/toggled", "Toggled", _ => new Handling());
        var html = EngineFixture.Body(await fixture.RenderAsync(page, "light", new Handling()), new Handling());
        string Pressed(string label) => Regex.Match(html, "<button type=\"submit\" name=\"_btn\"(?: role=\"radio\")? value=\"([^\"]+)\"[^>]*>(?:</button>)?" + label).Groups[1].Value;
        string Field(string label) => Regex.Match(html, "<input type=\"checkbox\"[^>]* name=\"(f\\d+)\"[^>]*>(?:<button[^>]*></button>)?" + label).Groups[1].Value;
        var (night, wrap, wide) = (new Handling(), new Handling(), new Handling());

        await fixture.PostInOrderAsync(page, night, ("_btn", Pressed("Night")));
        await fixture.PostInOrderAsync(page, night, (Field("Night"), "on"), ("_btn", Pressed("Night")));
        await fixture.PostInOrderAsync(page, wide, ("_btn", Pressed("Wide")));
        await fixture.PostInOrderAsync(page, wrap, (Field("Wrap"), "on"), ("_btn", Regex.Match(html, "name=\"_btn\" value=\"([^\"]+)\" hidden data-aioros-presses></button>Wrap").Groups[1].Value));
        await fixture.PostInOrderAsync(page, wrap, ("_btn", Regex.Match(html, "name=\"_btn\" value=\"([^\"]+)\" hidden data-aioros-presses></button>Wrap").Groups[1].Value));

        Assert.DoesNotContain("data-aioros-local", html, StringComparison.Ordinal);
        Assert.Equal(["Night True", "Night False"], night.Log);
        Assert.Equal(["Wide True"], wide.Log);
        Assert.Equal(["Wrap True", "Wrap False"], wrap.Log);
    }
}
