using System.Text.RegularExpressions;
using Aioros.Avalonia.Plans;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Styling;

namespace Aioros.Avalonia.Tests.Events;

public sealed class ThemedPageTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-580")]
    public async Task AFieldWhoseChangeThePagesCodeHandlesPostsAsItChangesAsync()
    {
        var model = new Handling();
        var page = PageServer.Page("/themed", "Themed", _ => model);
        var compiled = await fixture.RenderAsync(page, "light", model);
        var html = EngineFixture.Body(compiled, model);
        var field = Regex.Match(html, "<input type=\"checkbox\" role=\"switch\" name=\"(f[^\"]+)\"[^>]*data-change").Groups[1].Value;
        var form = Names.Form(html);

        var planned = await PlanForms.ApplyAsync(compiled.Plan, [model], form, new AdapterSlotResolver());
        var outcome = await fixture.PostInOrderAsync(page, model);

        Assert.NotEmpty(field);
        Assert.Null(planned);
        Assert.Equal(PostStatus.Rendered, outcome.Status);
    }

    [Fact]
    [Trait("AC", "ENGINE-581")]
    public async Task AThemeThePagesCodeSetsOnTheApplicationBecomesTheVisitorsThemeAsync()
    {
        var model = new Handling();
        var page = PageServer.Page("/themed", "Themed", _ => model);
        var before = await fixture.Engine.DispatchAsync(static () => Application.Current!.RequestedThemeVariant, TestContext.Current.CancellationToken);
        await fixture.Engine.DispatchAsync(static () => Application.Current!.RequestedThemeVariant = ThemeVariant.Dark, TestContext.Current.CancellationToken);

        try
        {
            var outcome = await fixture.PostInOrderAsync(page, model);
            var html = EngineFixture.Body(outcome.Page!, model);

            Assert.Equal("dark", outcome.Theme);
            Assert.Contains("#101418", outcome.Page!.Css + html, StringComparison.Ordinal);
            Assert.Equal(ThemeVariant.Dark, await fixture.Engine.DispatchAsync(static () => Application.Current!.RequestedThemeVariant, TestContext.Current.CancellationToken));
        }
        finally
        {
            await fixture.Engine.DispatchAsync(() => Application.Current!.RequestedThemeVariant = before, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    [Trait("AC", "ENGINE-974")]
    public async Task AButtonsCodeThatReadsTheApplicationsThemeReadsTheVisitorsAsync()
    {
        var page = PageServer.Page("/swapped", "Swapped", _ => new Handling());
        var before = await fixture.Engine.DispatchAsync(static () => Application.Current!.RequestedThemeVariant, TestContext.Current.CancellationToken);
        await fixture.Engine.DispatchAsync(static () => Application.Current!.RequestedThemeVariant = ThemeVariant.Dark, TestContext.Current.CancellationToken);

        try
        {
            async Task<string?> SwapAsync(string theme)
            {
                var model = new Handling();
                var html = EngineFixture.Body(await fixture.RenderAsync(page, theme, model), model);
                var press = System.Net.WebUtility.HtmlDecode(Regex.Match(html, "name=\"_btn\" value=\"([^\"]+)\"").Groups[1].Value);
                var outcome = await fixture.Engine.PostAsync(page, [model], Names.Form(html, ("_btn", press)), [], theme, TestContext.Current.CancellationToken);
                return outcome.Theme;
            }

            Assert.Equal("dark", await SwapAsync("light"));
            Assert.Equal("light", await SwapAsync("dark"));
            Assert.Equal(ThemeVariant.Dark, await fixture.Engine.DispatchAsync(static () => Application.Current!.RequestedThemeVariant, TestContext.Current.CancellationToken));
        }
        finally
        {
            await fixture.Engine.DispatchAsync(() => Application.Current!.RequestedThemeVariant = before, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    [Trait("AC", "ENGINE-991")]
    public async Task AThemeThePagesCodeSetsOnItsWindowBecomesTheVisitorsThemeAsync()
    {
        var page = PageServer.Page("/lit", "Lit", _ => new Handling());
        async Task<(string? Theme, string? Body)> PostAsync(string theme, bool planAnswers, bool check)
        {
            var model = new Handling();
            var html = EngineFixture.Body(await fixture.RenderAsync(page, theme, model), model);
            var form = check ? Names.Form(html, ("f0", "on")) : Names.Form(html, ("_btn", "0|"));
            var outcome = await fixture.Engine.PostAsync(page, [model], form, [], theme, planAnswers, TestContext.Current.CancellationToken);
            return (outcome.Theme, outcome.Page is { } answer ? EngineFixture.Body(answer, model) : null);
        }

        var planned = await PostAsync("light", planAnswers: true, check: false);
        var engine = await PostAsync("light", planAnswers: false, check: false);
        var back = await PostAsync("dark", planAnswers: true, check: false);
        var checkedBox = await PostAsync("light", planAnswers: true, check: true);

        Assert.Equal(["dark", "dark", "light", "dark"], [planned.Theme, engine.Theme, back.Theme, checkedBox.Theme]);
        Assert.Contains("Lights on", planned.Body, StringComparison.Ordinal);
        Assert.Contains("Lights on", engine.Body, StringComparison.Ordinal);
        Assert.Contains("Lights off", back.Body, StringComparison.Ordinal);
        Assert.NotNull(checkedBox.Body);
    }

    [Fact]
    [Trait("AC", "ENGINE-992")]
    public async Task AThemeVariantThePagesCodeSetsOnAThemeScopeIsWrittenAndKeptAsync()
    {
        var page = PageServer.Page("/scoped", "Scoped", _ => new Handling());
        var first = new Handling();
        var html = EngineFixture.Body(await fixture.RenderAsync(page, "light", first), first);
        var night = await fixture.Engine.PostAsync(page, [first], Names.Form(html, ("_btn", "0|")), [], "light", planAnswers: true, TestContext.Current.CancellationToken);
        var shown = night.Page is { } answer ? EngineFixture.Body(answer, first) : string.Empty;
        var effects = Regex.Match(shown, "name=\"_se\" value=\"([^\"]*)\"");
        var second = new Handling();
        var idle = await fixture.Engine.PostAsync(page, [second], Names.Form(shown, ("_btn", "1|"), ("_se", System.Net.WebUtility.HtmlDecode(effects.Groups[1].Value))), [], "light", planAnswers: true, TestContext.Current.CancellationToken);
        var kept = idle.Page is { } again ? EngineFixture.Body(again, second) : string.Empty;

        Assert.Null(night.Theme);
        Assert.Contains("color-scheme:dark", night.Page!.Css + shown, StringComparison.Ordinal);
        Assert.Contains("#101418", night.Page.Css + shown, StringComparison.Ordinal);
        Assert.Contains("RequestedThemeVariant", System.Net.WebUtility.HtmlDecode(effects.Groups[1].Value), StringComparison.Ordinal);
        Assert.Equal(["idle"], second.Log);
        Assert.Contains("#101418", idle.Page!.Css + kept, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-582")]
    public async Task AFieldWhoseChangeThePagesCodeHandlesChangesFromTheValueTheVisitorLeftAsync()
    {
        var model = new Handling();
        var page = PageServer.Page("/themed", "Themed", _ => model);
        var off = await fixture.PostInOrderAsync(page, model);
        var shown = EngineFixture.Body(off.Page!, model);
        var held = Regex.Match(shown, "<input type=\"hidden\" name=\"(_s\\d+)\" value=\"([^\"]+)\"");

        var on = await fixture.Engine.PostAsync(page, [model], Names.Form(shown, ("f0", "on"), (held.Groups[1].Value, held.Groups[2].Value)), [], "dark", TestContext.Current.CancellationToken);

        Assert.True(held.Success, shown);
        Assert.Equal("light", on.Theme);
    }

    [Fact]
    [Trait("AC", "ENGINE-583")]
    public async Task TheHandlerOfAFieldsChangeRunsOncePerChangeTheVisitorMadeAsync()
    {
        var page = PageServer.Page("/themed", "Themed", _ => new Handling());
        var first = new Handling();
        var off = await fixture.PostInOrderAsync(page, first);
        var second = new Handling();
        var on = await PostFromAsync(page, off, second, ("f0", "on"));
        var third = new Handling();
        var still = await PostFromAsync(page, on, third, ("f0", "on"));

        Assert.Equal(["dark"], first.Log);
        Assert.Equal(["light"], second.Log);
        Assert.Empty(third.Log);
        Assert.Null(still.Theme);
    }

    private async Task<PostOutcome> PostFromAsync(Aioros.Pages.PageDefinition page, PostOutcome answer, Handling model, params (string Key, string Value)[] fields)
    {
        var shown = EngineFixture.Body(answer.Page!, model);
        var held = Regex.Matches(shown, "<input type=\"hidden\" name=\"(_s\\d+)\" value=\"([^\"]*)\"").Select(static match => (match.Groups[1].Value, match.Groups[2].Value));
        return await fixture.Engine.PostAsync(page, [model], Names.Form(shown, [.. fields, .. held]), [], "light", TestContext.Current.CancellationToken);
    }
}
