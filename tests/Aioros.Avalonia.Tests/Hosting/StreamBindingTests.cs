using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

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
}
