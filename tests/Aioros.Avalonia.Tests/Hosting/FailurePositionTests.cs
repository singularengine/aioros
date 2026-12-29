using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Avalonia.Hosting;
using Aioros.Pages;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class FailurePositionTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-306")]
    public async Task APlanFailureNamesItsPlaceInTheXamlAsync()
    {
        var keys = await CompileAsync("keys", """
            <StackPanel>
                <StackPanel.KeyBindings><KeyBinding Gesture="Ctrl+Q" Command="{x:Static m:KeyCommands.Quit}" /></StackPanel.KeyBindings>
                <TextBlock Text="q" />
              </StackPanel>
            """, "<StackPanel>");
        var tag = await CompileAsync("tag", """
            <StackPanel>
                <TextBlock Text="Tagged" />
                <TextBlock Text="x" Tag="{Binding Name}" />
              </StackPanel>
            """, "<TextBlock Text=\"x\"");
        var planned = await CompileAsync("planned", """<TextBlock Text="{Binding Name}" />""", "<TextBlock");

        Assert.Contains("KeyBinding.Command", keys.Page.Failure, StringComparison.Ordinal);
        Assert.Equal(keys.Expected, keys.Page.FailureAt);
        Assert.Contains("TextBlock.Tag", tag.Page.Failure, StringComparison.Ordinal);
        Assert.Equal(tag.Expected, tag.Page.FailureAt);
        Assert.True(planned.Page.Reusable, planned.Page.Failure);
        Assert.Null(planned.Page.FailureAt);
        Assert.Equal("Pages/keys/Page.axaml(3,4)", new SourcePosition("Pages/keys/Page.axaml", 3, 4).ToString());
    }

    [Fact]
    [Trait("AC", "ENGINE-524")]
    public async Task APlanThatDoesNotReproduceAvaloniasRenderNamesTheElementWhereTheyPartAsync()
    {
        var (page, expected) = await CompileAsync("ticking", """
            <StackPanel>
                <TextBlock Text="Reads" />
                <TextBlock Text="{Binding Tick}" />
              </StackPanel>
            """, "<TextBlock Text=\"{Binding Tick}\"", new Ticking());

        Assert.False(page.Reusable);
        Assert.StartsWith("the compiled plan does not reproduce the Avalonia render: the content of a <", page.Failure, StringComparison.Ordinal);
        Assert.Contains(" differs from Avalonia's at byte ", page.Failure, StringComparison.Ordinal);
        Assert.Equal(expected, page.FailureAt);
    }

    [Fact]
    [Trait("AC", "ENGINE-881")]
    public async Task AValueALearnedSlotDidNotLearnNamesItsPlaceInTheXamlAsync()
    {
        var (page, expected) = await CompileAsync("unheld", """
            <StackPanel>
                <TextBlock Text="Rack" />
                <Border Width="4" Height="4" Background="{Binding Selected.Style, Converter={x:Static m:BottleLooks.Brush}}" />
              </StackPanel>
            """, "<Border", Rack.Red);
        var saved = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", page)]).Json, new Plans.AdapterSlotResolver()).Single().Page;

        var miss = Assert.Throws<PlanMissException>(() => EngineFixture.Body(page, Rack.White));
        var kept = Assert.Throws<PlanMissException>(() => EngineFixture.Body(saved, Rack.White));

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal((expected, expected), (miss.At, kept.At));
        Assert.Equal($"{expected}: ", miss.Located);
    }

    [Fact]
    [Trait("AC", "ENGINE-996")]
    public async Task ABindingThePlanCannotFollowNamesItsOwnElementAsync()
    {
        var run = await CompileAsync("run", """
            <StackPanel>
                <TextBlock>
                  <Run Text="Hello " />
                  <Run Text="{Binding Name[0]}" />
                </TextBlock>
              </StackPanel>
            """, "<Run Text=\"{Binding");

        Assert.False(run.Page.Reusable);
        Assert.Contains("Run.Text", run.Page.Failure, StringComparison.Ordinal);
        Assert.Equal(run.Expected, run.Page.FailureAt);
        Assert.All(run.Page.Failures, static failure => Assert.NotNull(failure.At));
    }

    private Task<(CompiledPage Page, SourcePosition Expected)> CompileAsync(string name, string body, string element) => CompileAsync(name, body, element, new Greeter());

    private async Task<(CompiledPage Page, SourcePosition Expected)> CompileAsync(string name, string body, string element, object model)
    {
        var source = $"Pages/{name}/Page.axaml";
        var xaml = ControlHarness.Xaml(body, model.GetType().Name);
        fixture.Sources.Override(source, xaml);
        var lines = xaml.Split('\n');
        var line = Array.FindIndex(lines, text => text.Contains(element, StringComparison.Ordinal));
        var page = await fixture.RenderAsync(new PageDefinition($"/{name}", source, _ => null, []), "light", model);
        return (page, new SourcePosition(Path.Combine(EngineFixture.ProjectDirectory, source), line + 1, lines[line].IndexOf(element, StringComparison.Ordinal) + 2));
    }
}
