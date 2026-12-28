using System.Net;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Controls;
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

    [Fact]
    [Trait("AC", "HANDLERS-25")]
    public async Task AValueAMultiBindingShowsIsNotKeptAsAHandlersChangeAsync()
    {
        var page = PageServer.Page("/titled", "Titled", _ => new Booking());
        var first = new Booking();
        var tuesday = await PressAsync(page, first, EngineFixture.Body(await fixture.RenderAsync(page, "light", first), first), "0|");
        var second = new Booking { Day = "Tuesday" };
        var afternoon = await PressAsync(page, second, tuesday, "1|Afternoon");
        var third = new Booking { Day = "Tuesday", Session = "Afternoon" };
        var again = await PressAsync(page, third, afternoon, "0|");

        Assert.Contains("Tuesday · Evening", tuesday, StringComparison.Ordinal);
        Assert.Contains("Tuesday · Afternoon", afternoon, StringComparison.Ordinal);
        Assert.Contains("Tuesday · Afternoon", again, StringComparison.Ordinal);
        Assert.Empty(Effects(again));
    }

    private async Task<string> PressAsync(Aioros.Pages.PageDefinition page, Booking model, string shown, string button)
    {
        var outcome = await fixture.Engine.PostAsync(page, [model], Names.Form(shown, ("_btn", button), ("_se", Effects(shown))), [], "light", planAnswers: false, TestContext.Current.CancellationToken);
        return EngineFixture.Body(outcome.Page!, model);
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
