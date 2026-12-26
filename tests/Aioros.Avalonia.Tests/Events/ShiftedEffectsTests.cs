using System.Net;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Events;

public sealed class ShiftedEffectsTests(EngineFixture fixture)
{
    private static readonly Aioros.Pages.PageDefinition Page = EngineFixture.Page("Shifted");

    [Fact]
    [Trait("AC", "HANDLERS-22")]
    public async Task WhatAHandlerChangedStaysWithTheControlItChangedWhenThePagesTreeMovesAsync()
    {
        var model = new Shifting();
        var tile = Regex.Match(EngineFixture.Body(await fixture.RenderAsync(Page, "light", model), model), "data-aioros-event=\"([^\"]+)\"").Groups[1].Value;

        var tapped = await AnswerAsync(model, ("_evt", tile + "|t|5,6,0,m"));
        var taken = await AnswerAsync(model, ("_btn", Button(tapped.Body)), ("_se", Effects(tapped.Body)));
        var again = await AnswerAsync(model, ("_btn", Button(taken.Body)), ("_se", Effects(taken.Body)));

        Assert.All([tapped, taken, again], answer =>
        {
            Assert.Contains("opacity:0.5", Rule(answer.Page, answer.Body, "aria-label=\"tile\""), StringComparison.Ordinal);
            Assert.DoesNotContain("opacity", Rule(answer.Page, answer.Body, "name=\"_btn\""), StringComparison.Ordinal);
            Assert.Matches("^[0-9]+\tc\tlit\t1\n$", Effects(answer.Body));
        });
    }

    private async Task<(CompiledPage Page, string Body)> AnswerAsync(Shifting model, params (string Key, string Value)[] fields)
    {
        var outcome = await fixture.PostAsync(Page, model, fields);
        Assert.Equal(PostStatus.Rendered, outcome.Status);
        return (outcome.Page!, EngineFixture.Body(outcome.Page!, model));
    }

    private static string Rule(CompiledPage page, string body, string mark)
    {
        var classes = Regex.Match(body, "<[^>]*" + mark + "[^>]*class=\"([^\"]*)\"").Groups[1].Value.Split(' ');
        return string.Concat(classes.Select(name => Regex.Match(page.Css, "\\." + name + "\\{[^}]*\\}").Value));
    }

    private static string Button(string body) => WebUtility.HtmlDecode(Regex.Match(body, "name=\"_btn\" value=\"([^\"]+)\"").Groups[1].Value);

    private static string Effects(string body) => WebUtility.HtmlDecode(Regex.Match(body, "name=\"_se\" value=\"([^\"]*)\"").Groups[1].Value);
}
