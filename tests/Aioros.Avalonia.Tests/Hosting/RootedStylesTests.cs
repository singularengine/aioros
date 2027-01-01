using Aioros.Avalonia.Hosting;
using Aioros.Runtime.Rendering;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class RootedStylesTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-158")]
    public async Task BoundBoxValuesOnControlsAreInlineStylesAsync()
    {
        const string Xaml = """
            <StackPanel>
              <Button Width="{Binding Size2}" Opacity="{Binding Size}" Foreground="{Binding Brush}" FontSize="{Binding Size2}">Go</Button>
              <CheckBox Margin="{Binding Gap}" Height="{Binding Size2}">Check</CheckBox>
              <TextBox Opacity="{Binding Size}" Text="t" />
              <Slider Width="{Binding Size2}" Value="3" />
              <ProgressBar Margin="{Binding Gap}" Value="4" />
              <DatePicker Opacity="{Binding Size}" />
              <Button Content="r"><Button.RenderTransform><RotateTransform Angle="{Binding Size2}" /></Button.RenderTransform></Button>
            </StackPanel>
            """;
        foreach (var (from, to) in new[] { (Tile.On, Tile.Off), (Tile.Off, Tile.On) })
        {
            var planned = await fixture.CompileAsync(Xaml, from);
            var saved = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", planned)]).Json, new Plans.AdapterSlotResolver()).Single().Page;
            var expected = EngineFixture.Body(await fixture.CompileAsync(Xaml, to), to);

            Assert.True(planned.Reusable, planned.Failure);
            Assert.Equal(expected, EngineFixture.Body(planned, to));
            Assert.Equal(expected, EngineFixture.Body(saved, to));
            Assert.Equal(5, System.Text.RegularExpressions.Regex.Count(expected, $"opacity:{to.Size.ToString(System.Globalization.CultureInfo.InvariantCulture)}[;\"]|margin:{to.Size2}px"));
        }

        var content = await fixture.CompileAsync("""<Button Foreground="{Binding Brush}"><TextBlock Text="Go" /></Button>""", Tile.On);
        Assert.False(content.Reusable);
        Assert.Contains("Button.Foreground", content.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-1003")]
    public async Task BoundBoxValuesReachEveryControlsElementWhateverWritesItAsync()
    {
        const string Xaml = """
            <StackPanel>
              <ListBox Margin="{Binding Gap}" Opacity="{Binding Size}"><ListBoxItem>One</ListBoxItem></ListBox>
              <PipsPager Margin="{Binding Gap}" Opacity="{Binding Size}" NumberOfPages="3" />
              <SplitView Margin="{Binding Gap}" Opacity="{Binding Size}" IsPaneOpen="True"><SplitView.Pane><TextBlock Text="Pane" /></SplitView.Pane><TextBlock Text="Body" /></SplitView>
              <Menu Margin="{Binding Gap}" Opacity="{Binding Size}"><MenuItem Header="File" /></Menu>
              <LayoutTransformControl Margin="{Binding Gap}" Opacity="{Binding Size}"><TextBlock Text="Turned" /></LayoutTransformControl>
              <TabControl Margin="{Binding Gap}" Opacity="{Binding Size}"><TabItem Header="A"><TextBlock Text="a" /></TabItem></TabControl>
              <Line Margin="{Binding Gap}" Opacity="{Binding Size}" StartPoint="0,0" EndPoint="80,20" Stroke="Black" />
              <Path Margin="{Binding Gap}" Opacity="{Binding Size}" Data="M0,0 L40,0 40,30 Z" Fill="Blue" />
              <Polygon Margin="{Binding Gap}" Opacity="{Binding Size}" Points="0,0 40,0 20,30" Fill="Blue" />
            </StackPanel>
            """;
        foreach (var (from, to) in new[] { (Tile.On, Tile.Off), (Tile.Off, Tile.On) })
        {
            var planned = await fixture.CompileAsync(Xaml, from);
            Assert.True(planned.Reusable, planned.Failure);
            var saved = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", planned)]).Json, new Plans.AdapterSlotResolver()).Single().Page;
            var expected = EngineFixture.Body(await fixture.CompileAsync(Xaml, to), to);

            Assert.Equal(expected, EngineFixture.Body(planned, to));
            Assert.Equal(expected, EngineFixture.Body(saved, to));
            Assert.Equal(9, System.Text.RegularExpressions.Regex.Count(expected, $"style=\"[^\"]*margin:{to.Size2}px"));
            Assert.Equal(9, System.Text.RegularExpressions.Regex.Count(expected, $"style=\"[^\"]*opacity:{to.Size.ToString(System.Globalization.CultureInfo.InvariantCulture)}[;\"]"));
        }
    }

    [Fact]
    [Trait("AC", "ENGINE-159")]
    public async Task BoundFramesOnControlsAreInlineStylesAsync()
    {
        const string Painted = """
            <StackPanel>
              <Button Background="{Binding Brush}">Go</Button>
              <ToggleButton Background="{Binding Brush}">T</ToggleButton>
              <TextBox Background="{Binding Brush}" Text="t" />
              <ComboBox Background="{Binding Brush}" />
            </StackPanel>
            """;
        const string Framed = """
            <StackPanel>
              <Button Padding="{Binding Pad}" CornerRadius="{Binding Radius}">Go</Button>
              <ToggleButton Padding="{Binding Pad}">T</ToggleButton>
              <TextBox Padding="{Binding Pad}" CornerRadius="{Binding Radius}" Text="t" />
              <ComboBox CornerRadius="{Binding Radius}" />
            </StackPanel>
            """;
        foreach (var (xaml, models) in new (string, object[])[] { (Painted, [Tile.On, Tile.Off]), (Framed, [Shaped.On, Shaped.Off]) })
        {
            foreach (var (from, to) in new[] { (models[0], models[1]), (models[1], models[0]) })
            {
                var planned = await fixture.CompileAsync(xaml, from);
                var saved = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", planned)]).Json, new Plans.AdapterSlotResolver()).Single().Page;
                var expected = EngineFixture.Body(await fixture.CompileAsync(xaml, to), to);

                Assert.True(planned.Reusable, planned.Failure);
                Assert.Equal(expected, EngineFixture.Body(planned, to));
                Assert.Equal(expected, EngineFixture.Body(saved, to));
            }
        }

        Assert.Equal(4, System.Text.RegularExpressions.Regex.Count(EngineFixture.Body(await fixture.CompileAsync(Painted, Tile.On), Tile.Off), "style=\"background:#00ff00\""));
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Count(EngineFixture.Body(await fixture.CompileAsync(Framed, Shaped.On), Shaped.Off), "padding:9px 9px 9px 9px[;\"]"));
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Count(EngineFixture.Body(await fixture.CompileAsync(Framed, Shaped.Off), Shaped.On), "padding:2px 3px 4px 1px;padding-inline:1px 3px[;\"]"));

        var check = await fixture.CompileAsync("""<CheckBox Padding="{Binding Pad}">Go</CheckBox>""", Shaped.On);
        Assert.False(check.Reusable);
        Assert.Contains("CheckBox.Padding", check.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-509")]
    public async Task BoundFillsOfBoxShapesAreInlineBackgroundsAsync()
    {
        const string Xaml = """
            <StackPanel>
              <Ellipse Width="12" Height="12" Fill="{Binding Color}" />
              <Rectangle Width="20" Height="10" Stroke="Black" StrokeThickness="1" Fill="{Binding Color}" />
              <ItemsControl ItemsSource="{Binding Rows}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:LegendRow">
                    <StackPanel Orientation="Horizontal" Spacing="6">
                      <Ellipse Width="8" Height="8" Fill="{Binding Color}" />
                      <TextBlock Text="{Binding Label}" />
                    </StackPanel>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        foreach (var (from, to) in new[] { (Legend.Warm, Legend.Cool), (Legend.Cool, Legend.Warm) })
        {
            var planned = await fixture.CompileAsync(Xaml, from);
            var saved = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", planned)]).Json, new Plans.AdapterSlotResolver()).Single().Page;
            var expected = EngineFixture.Body(await fixture.CompileAsync(Xaml, to), to);

            Assert.True(planned.Reusable, planned.Failure);
            Assert.Equal(expected, EngineFixture.Body(planned, to));
            Assert.Equal(expected, EngineFixture.Body(saved, to));
        }

        Assert.Equal(3, System.Text.RegularExpressions.Regex.Count(EngineFixture.Body(await fixture.CompileAsync(Xaml, Legend.Warm), Legend.Cool), "style=\"background:#0090ff\""));
        var drawn = await fixture.CompileAsync("""<Canvas Width="20" Height="20"><Ellipse Width="8" Height="8" Fill="{Binding Fill}" /></Canvas>""", new Painted(new global::Avalonia.Media.Immutable.ImmutableLinearGradientBrush([new(0, global::Avalonia.Media.Colors.Red), new(1, global::Avalonia.Media.Colors.Blue)])));
        Assert.True(drawn.Reusable, drawn.Failure);
        Assert.Contains("gradientUnits=\"userSpaceOnUse\" x1=\"0\" y1=\"0\" x2=\"8\" y2=\"8\"", EngineFixture.Body(drawn, new Painted(new global::Avalonia.Media.Immutable.ImmutableLinearGradientBrush([new(0, global::Avalonia.Media.Colors.Red), new(1, global::Avalonia.Media.Colors.Blue)]))), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-575")]
    public async Task ABoundBorderBrushIsAnInlineBorderColorAsync()
    {
        const string Xaml = """
            <StackPanel>
              <Border BorderBrush="{Binding Color}" BorderThickness="3,0,0,0" Padding="4"><TextBlock Text="Event" /></Border>
              <ItemsControl ItemsSource="{Binding Rows}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:LegendRow">
                    <Border BorderBrush="{Binding Color}" BorderThickness="3,0,0,0" Background="#eee"><TextBlock Text="{Binding Label}" /></Border>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        foreach (var (from, to) in new[] { (Legend.Warm, Legend.Cool), (Legend.Cool, Legend.Warm) })
        {
            var planned = await fixture.CompileAsync(Xaml, from);
            Assert.True(planned.Reusable, planned.Failure);
            var saved = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", planned)]).Json, new Plans.AdapterSlotResolver()).Single().Page;
            var expected = EngineFixture.Body(await fixture.CompileAsync(Xaml, to), to);

            Assert.Equal(expected, EngineFixture.Body(planned, to));
            Assert.Equal(expected, EngineFixture.Body(saved, to));
        }

        var page = await fixture.CompileAsync(Xaml, Legend.Warm);
        Assert.Equal(4, System.Text.RegularExpressions.Regex.Count(EngineFixture.Body(page, Legend.Cool), "style=\"border-color:#[0-9a-f]{6}\""));
        Assert.Contains("border-width:0px 0px 0px 3px;border-style:solid;", page.Css, StringComparison.Ordinal);
    }
}
