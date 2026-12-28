using System.Collections.Immutable;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the lab's control batch 7 found drawn wrong: Quiver, Rind, Sow, Hall, Trestle.</summary>
public sealed class BatchSevenTests(EngineFixture fixture)
{
    private static readonly string[] Headers = ["Recurve", "Longbow"];

    [Fact]
    [Trait("AC", "LAYOUT-242")]
    public async Task AnEmptyItemsControlKeepsItsMinimumHeightAsync()
    {
        const string Body = """
            <StackPanel Width="300" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TextBlock Text="This end" />
              <ItemsControl MinHeight="36">
                <ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Orientation="Horizontal" Spacing="6" /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
              </ItemsControl>
              <TextBlock Text="Ends shot" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);

        var (desktop, web) = await TextsAsync(Body, page, 400, 200, null);

        Assert.InRange(desktop["Ends shot"].Y - desktop["This end"].Y, 50, 60);
        Assert.InRange(web["Ends shot"].Y - desktop["Ends shot"].Y, -2, 2);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-149")]
    public async Task ALeftTabStripsSelectedPipeIsCentredBesideTheHeaderAsync()
    {
        var page = await fixture.CompileAsync("""
            <TabControl TabStripPlacement="Left" Width="400" Height="200" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TabItem Header="Recurve"><TextBlock Text="Bow" /></TabItem>
              <TabItem Header="Longbow"><TextBlock Text="Yew" /></TabItem>
            </TabControl>
            """);

        var pipe = await BrowserLayout.EvaluateAsync(page, 600, 400, """
            () => { const t = document.querySelector('[role=tab][aria-selected=true]'), p = getComputedStyle(t, '::after'), r = t.getBoundingClientRect(), top = parseFloat(p.top) + parseFloat(p.marginTop) + t.clientTop; return [p.height, p.width, Math.round(Math.abs(top + parseFloat(p.height) / 2 - r.height / 2)), Math.round(parseFloat(p.left))].join(' '); }
            """);

        Assert.Equal("24px 2px 0 12", pipe);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-150")]
    public async Task ALeftTabStripKeepsItsHeadersWidthInANarrowWindowAsync()
    {
        const string Body = """
            <TabControl TabStripPlacement="Left" Width="390" Height="200" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TabItem Header="Recurve"><TextBlock Text="A recurve bow drawn to the anchor at twenty eight inches" /></TabItem>
              <TabItem Header="Longbow"><TextBlock Text="Yew" /></TabItem>
            </TabControl>
            """;
        var page = await fixture.CompileAsync(Body);

        var (desktop, web) = await TextsAsync(Body, page, 390, 240, null);

        Assert.All(Headers, header => Assert.InRange(web[header].X + web[header].Width - (desktop[header].X + desktop[header].Width), -2, 2));
        Assert.InRange(web["A recurve bow drawn to the anchor at twenty eight inches"].X - desktop["A recurve bow drawn to the anchor at twenty eight inches"].X, -2, 2);
    }

    [Fact]
    [Trait("AC", "RANGES-183")]
    public async Task AStretchedProgressBarKeepsItsMarginsInsideItsCellAsync()
    {
        var page = await fixture.CompileAsync("""
            <Grid ColumnDefinitions="160,Auto" HorizontalAlignment="Left" VerticalAlignment="Top">
              <ProgressBar MinWidth="100" Height="8" Margin="10,0" Value="40" VerticalAlignment="Center" />
              <TextBlock Grid.Column="1" Text="Brie" />
            </Grid>
            """);

        Assert.Equal("10 140", await BrowserLayout.EvaluateAsync(page, 400, 200, """
            () => { const r = document.querySelector('progress').getBoundingClientRect(), g = document.querySelector('progress').parentElement.getBoundingClientRect(); return [r.left - g.left, r.width].map(Math.round).join(' '); }
            """));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-151")]
    public async Task ATreeRowWhoseTemplateHasAContextFlyoutStretchesAcrossItsRowAsync()
    {
        const string Body = """
            <TreeView ItemsSource="{Binding Aisles}" Width="300" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TreeView.DataTemplates>
                <TreeDataTemplate DataType="m:Aisle" ItemsSource="{Binding Errands}">
                  <Grid ColumnDefinitions="*,Auto">
                    <Grid.ContextFlyout><MenuFlyout><MenuItem Header="Rename" /></MenuFlyout></Grid.ContextFlyout>
                    <TextBlock Text="{Binding Title}" />
                    <TextBlock Grid.Column="1" Text="{Binding Count}" Margin="8,0" />
                  </Grid>
                </TreeDataTemplate>
                <DataTemplate DataType="m:Errand"><TextBlock Text="{Binding Title}" /></DataTemplate>
              </TreeView.DataTemplates>
            </TreeView>
            """;
        var page = await fixture.CompileAsync(Body, Errands.Flat);

        var (desktop, web) = await TextsAsync(Body, page, 340, 200, Errands.Flat);
        var counts = desktop.Keys.Where(static text => text.EndsWith(" chores", StringComparison.Ordinal) || text.EndsWith(" chore", StringComparison.Ordinal)).ToList();

        Assert.Equal(2, counts.Count);
        Assert.All(counts, count => Assert.InRange(web[count].X + web[count].Width - (desktop[count].X + desktop[count].Width), -2, 2));
    }

    [Fact]
    [Trait("AC", "BUTTONS-339")]
    public async Task AButtonsTextStaysOnOneLineInANarrowBoxAsync()
    {
        const string Body = """
            <Border Width="90" HorizontalAlignment="Left" VerticalAlignment="Top">
              <StackPanel Spacing="6">
                <Button Content="Seat them here" />
                <Button Content="Seat here now"><Button.Flyout><Flyout><TextBlock Text="Guests" /></Flyout></Button.Flyout></Button>
                <DropDownButton Content="Drop it down"><DropDownButton.Flyout><MenuFlyout><MenuItem Header="A" /></MenuFlyout></DropDownButton.Flyout></DropDownButton>
                <SplitButton Content="Split it up"><SplitButton.Flyout><MenuFlyout><MenuItem Header="A" /></MenuFlyout></SplitButton.Flyout></SplitButton>
                <ToggleButton Content="Toggle it now" />
                <RepeatButton Content="Repeat it now" />
                <TextBlock Text="Last" />
              </StackPanel>
            </Border>
            """;
        var page = await fixture.CompileAsync(Body);

        var (desktop, web) = await TextsAsync(Body, page, 300, 400, null);

        Assert.Equal(desktop.Keys, web.Keys);
        Assert.All(desktop, text => Assert.InRange(web[text.Key].Y - text.Value.Y, -3, 3));
    }

    [Fact]
    [Trait("AC", "BUTTONS-340")]
    public async Task ADropDownButtonsContentKeepsFluentsPaddingAsync()
    {
        const string Body = """
            <DropDownButton Content="Afternoon" Margin="20" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DropDownButton.Flyout><MenuFlyout><MenuItem Header="Morning" /></MenuFlyout></DropDownButton.Flyout>
            </DropDownButton>
            """;
        var page = await fixture.CompileAsync(Body);

        var (desktop, web) = await TextsAsync(Body, page, 300, 200, null);

        Assert.InRange(web["Afternoon"].X - desktop["Afternoon"].X, -1, 1);
        Assert.InRange(web["Afternoon"].Y - desktop["Afternoon"].Y, -2, 2);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-152")]
    public async Task ATabControlsPaddingFollowsAContainerQueryAsync()
    {
        const string Body = """
            <DockPanel Container.Name="side" Container.Sizing="Width">
              <DockPanel.Styles>
                <Style Selector="TabControl.side"><Setter Property="Padding" Value="40,0,0,0" /></Style>
                <ContainerQuery Name="side" Query="max-width:700">
                  <Style Selector="TabControl.side"><Setter Property="Padding" Value="4,0,0,0" /></Style>
                </ContainerQuery>
              </DockPanel.Styles>
              <TabControl Classes="side" TabStripPlacement="Left">
                <TabItem Header="Score"><TextBlock Text="Target" /></TabItem>
              </TabControl>
            </DockPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        static double Target(IEnumerable<LaidOutText> texts) => texts.Single(static text => text.Text == "Target").X - texts.Single(static text => text.Text == "Score").X;

        var desktop = new[] { Target((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 500, 300))).Texts), Target((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 1000, 300))).Texts) };
        var web = new[] { Target(await BrowserLayout.TextsAsync(page, 500, 300)), Target(await BrowserLayout.TextsAsync(page, 1000, 300)) };

        Assert.Equal(36, desktop[1] - desktop[0], 0.5);
        Assert.Equal(desktop.Select(static x => Math.Round(x)), web.Select(static x => Math.Round(x)));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-153")]
    public async Task ATabStripsItemsPresenterMarginIsKeptOnceAroundTheStripAsync()
    {
        const string Body = """
            <TabControl TabStripPlacement="Left">
              <TabControl.Styles>
                <Style Selector="TabControl /template/ ItemsPresenter#PART_ItemsPresenter"><Setter Property="Margin" Value="12,16,0,0" /></Style>
                <Style Selector="TabItem"><Setter Property="Margin" Value="0,2" /><Setter Property="MinHeight" Value="0" /></Style>
              </TabControl.Styles>
              <TabItem Header="Release"><TextBlock Text="Board" /></TabItem>
              <TabItem Header="Nightly"><TextBlock Text="Night" /></TabItem>
              <TabItem Header="Docs"><TextBlock Text="Site" /></TabItem>
            </TabControl>
            """;
        var page = await fixture.CompileAsync(Body);
        var (desktop, web) = await TextsAsync(Body, page, 600, 400, null);
        string[] tabs = ["Release", "Nightly", "Docs"];

        Assert.Equal(tabs.Select(tab => (Math.Round(desktop[tab].X), Math.Round(desktop[tab].Y))), tabs.Select(tab => (Math.Round(web[tab].X), Math.Round(web[tab].Y))));
    }

    [Fact]
    [Trait("AC", "TEXT-233")]
    public async Task ANumberBoxWhoseMaximumIsBoundIsPlannedAsync()
    {
        const string Body = """<NumericUpDown Value="{Binding Crew}" Minimum="1" Maximum="{Binding Berths}" Width="140" HorizontalAlignment="Left" />""";

        var page = await fixture.PlansLikeAvaloniaAsync(Body, new Mooring(6), new Mooring(4));

        Assert.Contains(" min=\"1\" max=\"6\"", EngineFixture.Body(page, new Mooring(6)), StringComparison.Ordinal);
        Assert.Contains(" min=\"1\" max=\"4\"", EngineFixture.Body(page, new Mooring(4)), StringComparison.Ordinal);
    }

    private async Task<(ImmutableDictionary<string, LaidOutText> Desktop, ImmutableDictionary<string, LaidOutText> Web)> TextsAsync(string body, CompiledPage page, int width, int height, object? model)
    {
        static ImmutableDictionary<string, LaidOutText> Keyed(IEnumerable<LaidOutText> texts) =>
            texts.GroupBy(static text => text.Text, StringComparer.Ordinal).ToImmutableDictionary(static group => group.Key, static group => group.First(), StringComparer.Ordinal);
        var desktop = model is null
            ? await fixture.CaptureInAsync(body, new CaptureOptions("light", width, height))
            : await fixture.CaptureInAsync(body, new CaptureOptions("light", width, height), model);
        var web = await BrowserLayout.TextsAsync(page, model is null ? EngineFixture.Body(page) : EngineFixture.Body(page, model), width, height);
        return (Keyed(desktop.Texts), Keyed(web));
    }
}
