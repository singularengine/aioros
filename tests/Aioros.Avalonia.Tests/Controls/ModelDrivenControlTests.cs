using System.Text;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>Values of controls the lab apps bound to the model, followed by the plan and drawn as Avalonia draws them.</summary>
public sealed class ModelDrivenControlTests(EngineFixture fixture)
{
    private static readonly Studio First = new();

    [Fact]
    [Trait("AC", "BUTTONS-142")]
    public async Task AToggleAStateTransformsInAListKeepsItsRestLookInItsClassAsync()
    {
        const string Body = """
            <StackPanel>
              <StackPanel.Styles><Style Selector="ToggleButton.star:checked"><Setter Property="RenderTransform" Value="scale(1.2)" /></Style></StackPanel.Styles>
              <ItemsControl ItemsSource="{Binding Readings}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Probe"><ToggleButton Classes="star" IsChecked="{Binding On, Mode=OneWay}" Content="Star" /></DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new Telemetry(), Telemetry.Other);
        var rules = planned.Css.Split('\n');

        Assert.Contains(rules, rule => rule.Contains(":has(>input:checked){", StringComparison.Ordinal) && rule.Contains("transform:matrix(1.2,0,0,1.2,0,0)!important", StringComparison.Ordinal));
        Assert.DoesNotContain(rules, rule => rule.StartsWith(".k", StringComparison.Ordinal) && rule.Contains("transform:matrix", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "BUTTONS-135")]
    public async Task ToggleButtonTextsTheModelGivesFollowItAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="6" Orientation="Horizontal" HorizontalAlignment="Left" VerticalAlignment="Top">
              <ToggleButton Content="{Binding Caption}" />
              <ToggleButton Content="Pin" />
            </StackPanel>
            """;
        var planned = await FollowsAsync(Body, 200, 60);
        var held = await fixture.PlansLikeAvaloniaAsync("""<ToggleButton><TextBlock Classes="held" Text="{Binding Caption}" /></ToggleButton>""", First, Studio.Other);

        Assert.Single(EngineFixture.Body(planned, Studio.Other).Split("Saved").Skip(1));
        Assert.Matches("<div class=\"k[0-9a-f]+\">Saved</div></label>$", EngineFixture.Body(held, Studio.Other));
    }

    [Fact]
    [Trait("AC", "BUTTONS-136")]
    public async Task ToggleButtonsInsideListItemsAreNoLabelsInsideLabelsAsync()
    {
        var page = await fixture.CompileAsync("""
            <ListBox Width="200" HorizontalAlignment="Left">
              <ListBoxItem><StackPanel Orientation="Horizontal" Spacing="8"><TextBlock Text="Ash" /><ToggleButton Content="Star" /></StackPanel></ListBoxItem>
              <ListBoxItem><StackPanel Orientation="Horizontal" Spacing="8"><TextBlock Text="Elm" /><ToggleButton Content="Star" /></StackPanel></ListBoxItem>
            </ListBox>
            """);
        var html = EngineFixture.Body(page, [null]);
        var pressed = await BrowserLayout.ClickAndEvaluateAsync(page, 400, 300, "[role=radiogroup]>label:nth-of-type(2) .vc", "() => document.querySelectorAll('.vc')[1].checked", """
            () => [document.querySelectorAll('.vc')[1].checked, document.querySelectorAll('[role=radiogroup]>label>input')[1].checked].join(' ')
            """);
        var chosen = await BrowserLayout.ClickAndEvaluateAsync(page, 400, 300, "text=Elm", "() => document.querySelectorAll('[role=radiogroup]>label>input')[1].checked", "() => String(document.querySelectorAll('.vc')[1].checked)");

        Assert.DoesNotMatch("<label[^>]*>(?:(?!</label>).)*<label", html);
        Assert.Equal(2, html.Split("class=\"vh vc\"").Length - 1);
        Assert.Equal("true false", pressed);
        Assert.Equal("false", chosen);
    }

    [Fact]
    [Trait("AC", "TEXT-101")]
    public async Task PlaceholdersTheModelGivesFollowItAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="6" Width="200" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TextBox PlaceholderText="{Binding Hint}" />
              <NumericUpDown PlaceholderText="{Binding Hint}" />
            </StackPanel>
            """;
        var planned = await FollowsAsync(Body, 240, 110);
        var masked = await fixture.CompileAsync("""<MaskedTextBox Mask="000" PlaceholderText="{Binding Hint}" />""", First);

        Assert.Equal(2, EngineFixture.Body(planned, Studio.Other).Split("placeholder=\"Search regions\"").Length - 1);
        Assert.False(masked.Reusable);
        Assert.Contains("MaskedTextBox.PlaceholderText is bound", masked.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "RANGES-42")]
    public async Task DisplayRangesTheModelGivesFollowItAsync()
    {
        const string Body = """<CalendarDatePicker SelectedDate="{Binding Picked}" DisplayDateStart="{Binding FirstDate}" DisplayDateEnd="{Binding LastDate}" />""";
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, First, Studio.Other);

        Assert.Contains("min=\"2026-03-01\" max=\"2026-03-31\"", EngineFixture.Body(planned, First), StringComparison.Ordinal);
        Assert.Contains("min=\"2026-04-01\" max=\"\"", EngineFixture.Body(planned, Studio.Other), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-109")]
    public async Task LayoutScalesTheModelGivesAreLaidOutAsAvaloniaLaysThemOutAsync()
    {
        const string Body = """
            <StackPanel Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <LayoutTransformControl HorizontalAlignment="Left">
                <LayoutTransformControl.LayoutTransform><ScaleTransform ScaleX="{Binding Zoom}" ScaleY="{Binding Zoom}" /></LayoutTransformControl.LayoutTransform>
                <Grid Width="200" Height="100" Background="Red" ColumnDefinitions="*,*"><Border Grid.Column="1" Background="Blue" /></Grid>
              </LayoutTransformControl>
              <Border Width="30" Height="10" Background="Green" HorizontalAlignment="Left" />
              <LayoutTransformControl HorizontalAlignment="Left">
                <LayoutTransformControl.LayoutTransform><ScaleTransform ScaleX="0.5" ScaleY="0.5" /></LayoutTransformControl.LayoutTransform>
                <Grid Width="120" Height="40" Background="Orange" ColumnDefinitions="*,*"><Border Background="Purple" /></Grid>
              </LayoutTransformControl>
            </StackPanel>
            """;
        var planned = await FollowsAsync(Body, 240, 140);
        var unsized = await fixture.CompileAsync("""<LayoutTransformControl><LayoutTransformControl.LayoutTransform><ScaleTransform ScaleX="{Binding Zoom}" ScaleY="{Binding Zoom}" /></LayoutTransformControl.LayoutTransform><Border Background="Red" /></LayoutTransformControl>""", First);

        Assert.Contains("min-width:calc(200px*0.75);min-height:calc(100px*0.75)", EngineFixture.Body(planned, Studio.Other), StringComparison.Ordinal);
        Assert.Contains("transform:scale(0.75,0.75)", EngineFixture.Body(planned, Studio.Other), StringComparison.Ordinal);
        Assert.False(unsized.Reusable);
        Assert.Contains("without a fixed Width and Height", unsized.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-110")]
    public async Task ScrollOffsetsTheModelGivesScrollTheViewerAsync()
    {
        const string Body = """
            <ScrollViewer Width="100" Height="80" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top" HorizontalScrollBarVisibility="Auto" Offset="{Binding Offset}">
              <Grid Width="300" Height="300" Background="Red" ColumnDefinitions="*,*" RowDefinitions="*,*"><Border Background="Blue" /></Grid>
            </ScrollViewer>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, First, Studio.Other);
        var module = Encoding.UTF8.GetString(Aioros.Targets.Ssr.Documents.ScrollScript.Bytes.Span);
        var scrolled = await BrowserLayout.EvaluateAsync(planned, EngineFixture.Body(planned, Studio.Other), 200, 140, $$"""
            async () => {
              const s = document.querySelector('[data-aioros-offset]'),
                module = (await import(URL.createObjectURL(new Blob([{{System.Text.Json.JsonSerializer.Serialize(module)}}], { type: 'text/javascript' })))).default,
                at = () => s.scrollLeft + ',' + s.scrollTop,
                loaded = at();
              s.scrollTo(5, 6);
              module.i();
              const kept = at();
              s.dataset.aiorosOffset = '10,20';
              module.i();
              return [loaded, kept, at()].join(' ');
            }
            """);

        Assert.Contains("data-aioros-offset=\"40,30\"", EngineFixture.Body(planned, Studio.Other), StringComparison.Ordinal);
        Assert.Equal("40,30 5,6 10,20", scrolled);
    }

    [Fact]
    [Trait("AC", "LAYOUT-120")]
    public async Task AnOffsetThePagesCodeSetsAsItLoadsScrollsTheViewerAsync()
    {
        var page = PageServer.Page("/scrolled", "Scrolled", _ => new Handling());
        var html = EngineFixture.Body(await fixture.RenderAsync(page, "light", new Handling()), new Handling());

        Assert.Equal(["data-aioros-offset=\"0,700\""], System.Text.RegularExpressions.Regex.Matches(html, "data-aioros-offset=\"[^\"]*\"").Select(static match => match.Value));
    }

    [Fact]
    [Trait("AC", "ENGINE-557")]
    public async Task BoundPropertiesOfControlsThatDrawNothingKeepThePlanAsync()
    {
        var planned = await fixture.PlansLikeAvaloniaAsync("""<Panel><TextBlock Text="{Binding Caption}" /><m:QuietToaster Items="{Binding Toasts}" /></Panel>""", First, Studio.Other);
        var drawn = await fixture.CompileAsync("""<Panel><m:Marquee Items="{Binding Toasts}" /></Panel>""", First);

        Assert.Contains("Saved", EngineFixture.Body(planned, Studio.Other), StringComparison.Ordinal);
        Assert.True(drawn.Reusable, drawn.Failure);
        Assert.Equal(EngineFixture.Body(await fixture.CompileAsync("""<Panel><m:Marquee Items="{Binding Toasts}" /></Panel>""", First), First), EngineFixture.Body(drawn, First));
    }

    /// <summary>Checks that the page plans like Avalonia for two models and that its plan, given the second, draws what Avalonia draws for it.</summary>
    private async Task<CompiledPage> FollowsAsync(string body, int width, int height)
    {
        var planned = await fixture.PlansLikeAvaloniaAsync(body, First, Studio.Other);
        var desktop = await fixture.CaptureAsync(body, Studio.Other, width, height);
        var web = await BrowserLayout.ScreenshotAsync(planned, EngineFixture.Body(planned, Studio.Other), width, height);
        Assert.InRange(Pixels.Differing(desktop, web, width, height), 0, 0.03);
        return planned;
    }
}
