using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Microsoft.Extensions.Time.Testing;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class StreamBindingTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-120")]
    public async Task StreamBindingsShowTheLatestValueAsync()
    {
        const string Xaml = """
            <StackPanel>
              <TextBlock Text="{Binding Title^}" IsVisible="{Binding Title^, Converter={x:Static StringConverters.IsNotNullOrEmpty}}" />
              <TextBlock Text="{Binding Note^}" />
            </StackPanel>
            """;
        var planned = await fixture.CompileAsync(Xaml, Headline.First);
        var saved = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", planned)]).Json, new Plans.AdapterSlotResolver()).Single().Page;

        Assert.True(planned.Reusable, planned.Failure);
        foreach (var model in new Func<Headline>[] { () => Headline.First, () => Headline.Second, () => Headline.Blank })
        {
            var rendered = model();
            var expected = EngineFixture.Body(await fixture.CompileAsync(Xaml, rendered), rendered);
            var fresh = model();
            Assert.Equal(expected, EngineFixture.Body(planned, fresh));
            Assert.Equal(expected, EngineFixture.Body(saved, fresh));
            Assert.Equal(0, fresh.Title.Open);
            Assert.Contains($">{await fresh.Note}<", expected, StringComparison.Ordinal);
        }

        Assert.Contains(">Hello<", EngineFixture.Body(planned, Headline.First), StringComparison.Ordinal);
        Assert.Contains(">World<", EngineFixture.Body(planned, Headline.Second), StringComparison.Ordinal);

        var quiet = await fixture.CompileAsync(Xaml, Headline.Quiet);
        Assert.False(quiet.Reusable);
        Assert.Contains("'Title^'", quiet.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-850")]
    public async Task ATextBoundToAStreamThatGaveNothingYetShowsItsFallbackFromThePlanAsync()
    {
        const string Xaml = """
            <StackPanel>
              <TextBlock Text="{Binding ExitPoll^, FallbackValue='Waiting for the exit poll…'}" />
              <TextBlock Text="{Binding Pending^}" />
            </StackPanel>
            """;
        var planned = await fixture.CompileAsync(Xaml, ExitPolls.Running);
        var saved = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", planned)]).Json, new Plans.AdapterSlotResolver()).Single().Page;
        var formatted = await fixture.CompileAsync(Xaml.Replace("{Binding Pending^}", "{Binding Pending^, StringFormat='Count: {0}'}", StringComparison.Ordinal), ExitPolls.Running);

        Assert.True(planned.Reusable, planned.Failure);
        foreach (var model in new Func<ExitPolls>[] { () => ExitPolls.Running, () => ExitPolls.Done })
        {
            var expected = EngineFixture.Body(await fixture.CompileAsync(Xaml, model()), model());
            Assert.Equal(expected, EngineFixture.Body(planned, model()));
            Assert.Equal(expected, EngineFixture.Body(saved, model()));
        }

        Assert.Contains(">Waiting for the exit poll…<", EngineFixture.Body(planned, ExitPolls.Running), StringComparison.Ordinal);
        Assert.Contains(">Harbour Party ahead<", EngineFixture.Body(planned, ExitPolls.Done), StringComparison.Ordinal);
        Assert.Contains(">counted<", EngineFixture.Body(planned, ExitPolls.Done), StringComparison.Ordinal);
        Assert.False(formatted.Reusable);
        Assert.Contains("'Pending^'", formatted.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-997")]
    public async Task TheSelfCheckReadsAStreamAtTheSameInstantOnBothSidesAsync()
    {
        var time = new FakeTimeProvider();
        var model = new TickingFeed(time);
        var xaml = ControlHarness.Xaml("<TextBlock Text=\"{Binding Feed^, StringFormat='{}{0}%'}\" />", nameof(TickingFeed));
        var shown = string.Empty;

        var page = await fixture.Host.InvokeAsync(() => PageWindows.With(() => fixture.Sources.Parse(xaml), "light", (window, root) =>
        {
            root.DataContext = model;
            time.Advance(TimeSpan.FromSeconds(1.7));
            shown = root.GetVisualDescendants().OfType<TextBlock>().Single().Text ?? string.Empty;
            return VerifiedPlans.Compile(window, root, [model], null);
        }), TestContext.Current.CancellationToken);

        Assert.Equal("1%", shown);
        Assert.True(page.Reusable, page.Failure);
        Assert.Contains(">0%<", EngineFixture.Body(page, model), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-998")]
    public async Task AStreamThatGivesAValueDuringTheSelfCheckHasItCheckedAgainAsync()
    {
        var time = new FakeTimeProvider();
        using var model = new Turnout(time);
        var xaml = ControlHarness.Xaml("<StackPanel><TextBlock Text=\"{Binding Label}\" /><TextBlock Text=\"{Binding Count^}\" /></StackPanel>", nameof(Turnout));

        var page = await fixture.Host.InvokeAsync(() => PageWindows.With(() => fixture.Sources.Parse(xaml), "light", (window, root) =>
        {
            root.DataContext = model;
            model.Arm();
            return VerifiedPlans.Compile(window, root, [model], null);
        }), TestContext.Current.CancellationToken);

        Assert.True(page.Reusable, page.Failure);
        Assert.Contains(">1<", EngineFixture.Body(page, model), StringComparison.Ordinal);
    }
}
