using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>Bindings the lab's audit of 2026-12-26 found sending Wavelength's, Kinship's, Forge's, Helpdesk's and Chorus's pages to the engine.</summary>
public sealed class AuditPlanTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "BUTTONS-331")]
    public async Task ASplitOrDropDownButtonsBoundTextFollowsTheModelAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" Spacing="10">
              <SplitButton Content="{Binding Label}" Command="{Binding StartCommand}">
                <SplitButton.Flyout><MenuFlyout><MenuItem Header="Remove from this device" /></MenuFlyout></SplitButton.Flyout>
              </SplitButton>
              <DropDownButton Content="{Binding Label}">
                <DropDownButton.Flyout><MenuFlyout><MenuItem Header="Copy link" /></MenuFlyout></DropDownButton.Flyout>
              </DropDownButton>
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Download.First, Download.Other);
        var other = EngineFixture.Body(planned, Download.Other);

        Assert.Equal(2, other.Split("Downloaded · 42 MB").Length - 1);
        Assert.DoesNotContain(">Download<", other, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-207")]
    public async Task ALayoutTransformAConverterGivesIsLaidOutAsAvaloniaLaysItOutAsync()
    {
        const string Body = """
            <StackPanel Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <LayoutTransformControl HorizontalAlignment="Left" LayoutTransform="{Binding Zoom, Converter={x:Static m:Zooms.Scale}}">
                <Grid Width="200" Height="100" Background="Red" ColumnDefinitions="*,*"><Border Grid.Column="1" Background="Blue" /></Grid>
              </LayoutTransformControl>
              <Border Width="30" Height="10" Background="Green" HorizontalAlignment="Left" />
              <LayoutTransformControl HorizontalAlignment="Left" LayoutTransform="{Binding Angle, Converter={x:Static m:Zooms.Turn}}">
                <Grid Width="120" Height="40" Background="Orange" ColumnDefinitions="*,*"><Border Background="Purple" /></Grid>
              </LayoutTransformControl>
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Zoomed.First, Zoomed.Other);
        var other = EngineFixture.Body(planned, Zoomed.Other);
        var desktop = await fixture.CaptureAsync(Body, Zoomed.Other, 240, 220);
        var web = await BrowserLayout.ScreenshotAsync(planned, other, 240, 220);
        var unsized = await fixture.CompileAsync("""<LayoutTransformControl LayoutTransform="{Binding Zoom, Converter={x:Static m:Zooms.Scale}}"><Border Background="Red" /></LayoutTransformControl>""", Zoomed.First);

        Assert.Contains("width:150px;height:75px", other, StringComparison.Ordinal);
        Assert.Contains("width:40px;height:120px", other, StringComparison.Ordinal);
        Assert.InRange(Pixels.Differing(desktop, web, 240, 220), 0, 0.03);
        Assert.False(unsized.Reusable);
        Assert.Contains("without a fixed Width and Height", unsized.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-860")]
    public async Task AContentAViewLocatorBuildsTakesTheViewOfItsTypeAsync()
    {
        const string Body = """
            <StackPanel Spacing="8">
              <StackPanel.DataTemplates><m:PartViews /></StackPanel.DataTemplates>
              <ContentControl Content="{Binding Selected.Settings}" />
              <ItemsControl ItemsSource="{Binding Parts}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:FormPart"><Border Padding="4"><ContentControl Content="{Binding}" /></Border></DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, PartSheet.First, PartSheet.Other);
        var other = EngineFixture.Body(planned, PartSheet.Other);

        Assert.Contains(">Meal<", other, StringComparison.Ordinal);
        Assert.Contains(">Window, Aisle<", other, StringComparison.Ordinal);
        Assert.Contains(">Fish, Pasta<", other, StringComparison.Ordinal);
        Assert.Throws<Aioros.Runtime.Rendering.PlanMissException>(() => EngineFixture.Body(planned, PartSheet.Unheld));
    }

    [Fact]
    [Trait("AC", "ITEMS-346")]
    public async Task ASelectsPlaceholderTheModelGivesFollowsTheModelAsync()
    {
        var planned = await fixture.PlansLikeAvaloniaAsync("""<ComboBox Width="200" PlaceholderText="{Binding First}" />""", Stall.Bread, Stall.Fish, Stall.Empty);

        Assert.Contains("selected>Fish &amp; chips</option>", EngineFixture.Body(planned, Stall.Fish), StringComparison.Ordinal);
        Assert.DoesNotContain("<option", EngineFixture.Body(planned, Stall.Empty), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-861")]
    public async Task ALayoutThatShowsItsPageThroughALibrarysHostWritesThePageInItsModelsScopeAsync()
    {
        var page = EngineFixture.Page("Staged", "Pages/StagedShell/Layout.axaml");
        var planned = await fixture.RenderAsync(page, "light", new StageShell("Larkfield", Concert.Spring), Concert.Spring);
        Assert.True(planned.Reusable, planned.Failure);
        var saved = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", planned)]).Json, new Plans.AdapterSlotResolver()).Single().Page;
        var expected = EngineFixture.Body(await fixture.RenderAsync(page, "light", new StageShell("Harbour", Concert.Winter), Concert.Winter), new StageShell("Harbour", Concert.Winter), Concert.Winter);
        var missing = await fixture.RenderAsync(page, "light", new StageShell("Larkfield", null), null);
        var other = await fixture.RenderAsync(page, "light", new StageShell("Larkfield", Concert.Winter), Concert.Spring);

        Assert.Equal(expected, EngineFixture.Body(planned, new StageShell("Harbour", Concert.Winter), Concert.Winter));
        Assert.Equal(expected, EngineFixture.Body(saved, new StageShell("Harbour", Concert.Winter), Concert.Winter));
        Assert.Contains(">Snow on Thrale<", expected, StringComparison.Ordinal);
        Assert.True(missing.Reusable, missing.Failure);
        Assert.Contains(">Nothing to show<", EngineFixture.Body(missing, new StageShell("Larkfield", null), null), StringComparison.Ordinal);
        Assert.False(other.Reusable);
        Assert.Contains("the data context is not the current scope", other.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-862")]
    public async Task ABrushAConverterKeepsForAValueIsLearnedPerValueAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding All}" Width="240">
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:Voice">
                  <ProgressBar Maximum="1" Value="{Binding Share}" Foreground="{Binding Name, Converter={x:Static m:SectionLooks.Section}}" />
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Voices.First);
        var expected = EngineFixture.Body(await fixture.CompileAsync(Body, Voices.Other), Voices.Other);
        var other = await Task.Run(() => EngineFixture.Body(planned, Voices.Other), TestContext.Current.CancellationToken);

        Assert.Equal(expected, other);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(other, "class=\"(pb[0-9a-f]+) ").Select(match => match.Groups[1].Value).Distinct().Count());
        await Assert.ThrowsAsync<PlanMissException>(() => Task.Run(() => EngineFixture.Body(planned, Voices.Unheld), TestContext.Current.CancellationToken));
    }
}
