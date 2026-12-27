using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Plans;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Events;

public sealed class SwitchedPageTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-887")]
    public async Task APostThatLeavesAThemeSwitchAsTheVisitorLeftItIsAnsweredByThePlanAsync()
    {
        var page = PageServer.Page("/switched", "Switched", _ => new Handling());
        var on = await fixture.PostInOrderAsync(page, new Handling(), ("f0", "on"));
        var shown = EngineFixture.Body(on.Page!, new Handling());
        var held = Regex.Match(shown, "<input type=\"hidden\" name=\"(_s\\d+)\" value=\"([^\"]+)\"");
        var press = Names.Form(shown, ("f0", "on"), ("_btn", "0|"), (held.Groups[1].Value, held.Groups[2].Value));
        var flip = press.Remove(Names.Form(shown, ("f0", "on")).Keys.Single());
        var compiled = await fixture.RenderAsync(page, "dark", new Handling());

        var model = new Handling();
        string planned;
        PostStatus? status;
        using (LocalValues.Use())
        {
            status = await PlanForms.ApplyAsync(compiled.Plan, [model], press, new AdapterSlotResolver());
            planned = EngineFixture.Body(compiled, new Handling());
        }

        var engined = new Handling();
        var engine = await fixture.Engine.PostAsync(page, [engined], press, [], "dark", TestContext.Current.CancellationToken);

        Assert.Equal("dark", on.Theme);
        Assert.Null(PlanForms.Refusal(compiled.Plan, [new Handling()], press, new AdapterSlotResolver()));
        Assert.Equal(PostStatus.Rendered, status);
        Assert.Equal(1, model.Pressed);
        Assert.Equal((PostStatus.Rendered, 1), (engine.Status, engined.Pressed));
        Assert.Equal(EngineFixture.Body(engine.Page!, new Handling()), planned);
        Assert.Contains("checked>", planned, StringComparison.Ordinal);
        Assert.Null(engine.Theme);
        Assert.StartsWith("it changes fields whose change the page's code handles: f", PlanForms.Refusal(compiled.Plan, [new Handling()], flip, new AdapterSlotResolver()), StringComparison.Ordinal);
        Assert.Null(await PlanForms.ApplyAsync(compiled.Plan, [new Handling()], flip, new AdapterSlotResolver()));
    }
}
