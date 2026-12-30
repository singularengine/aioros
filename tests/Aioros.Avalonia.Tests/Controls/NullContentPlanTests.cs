using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class NullContentPlanTests(EngineFixture fixture)
{
    private const string Body = """
        <ContentControl Width="200" Height="120" HorizontalAlignment="Left" VerticalAlignment="Top" Content="{Binding Parcel}">
          <ContentControl.ContentTemplate>
            <DataTemplate x:DataType="m:Parcel">
              <StackPanel>
                <TextBlock Text="{Binding Label}" />
                <Canvas Width="200" Height="80">
                  <Path Stroke="#22d3ee" StrokeThickness="3" IsVisible="{Binding Express}" Data="M0,60 C60,60 80,10 200,10" />
                </Canvas>
              </StackPanel>
            </DataTemplate>
          </ContentControl.ContentTemplate>
        </ContentControl>
        """;

    private const string Charted = """
        <Grid RowDefinitions="Auto,*,Auto" Width="460" Height="420">
          <Grid.Resources>
            <DataTemplate x:Key="Chart" x:DataType="m:ChartSheet">
              <Panel>
                <ItemsControl ItemsSource="{Binding Facets}">
                  <ItemsControl.ItemsPanel><ItemsPanelTemplate><Canvas /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
                  <ItemsControl.ItemTemplate>
                    <DataTemplate x:DataType="m:ChartFace">
                      <Polygon Points="{Binding Points}" Fill="#25204b" ToolTip.Tip="{Binding Tip}" />
                    </DataTemplate>
                  </ItemsControl.ItemTemplate>
                </ItemsControl>
                <ItemsControl ItemsSource="{Binding Marks}">
                  <ItemsControl.ItemsPanel><ItemsPanelTemplate><Canvas /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
                  <ItemsControl.Styles>
                    <Style Selector="ContentPresenter" x:DataType="m:Mark">
                      <Setter Property="Canvas.Left" Value="{Binding X}" />
                      <Setter Property="Canvas.Top" Value="{Binding Y}" />
                    </Style>
                  </ItemsControl.Styles>
                  <ItemsControl.ItemTemplate>
                    <DataTemplate x:DataType="m:Mark"><TextBlock Text="{Binding Text}" /></DataTemplate>
                  </ItemsControl.ItemTemplate>
                </ItemsControl>
              </Panel>
            </DataTemplate>
          </Grid.Resources>
          <TextBlock Text="Orders" />
          <Viewbox Grid.Row="1" Stretch="Uniform">
            <ContentControl Content="{Binding ChartSheet}" ContentTemplate="{StaticResource Chart}" Width="420" Height="300" />
          </Viewbox>
          <Grid Grid.Row="2" ColumnDefinitions="*,Auto">
            <ItemsControl ItemsSource="{Binding Legend}">
              <ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Orientation="Horizontal" Spacing="16" /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
            </ItemsControl>
            <TextBlock Grid.Column="1" Text="live" />
          </Grid>
        </Grid>
        """;

    private static readonly string Transitioning = Body.Replace("ContentControl", "TransitioningContentControl", StringComparison.Ordinal)
        .Replace("<TextBlock Text=\"{Binding Label}\" />", "<TextBlock><Run Text=\"{Binding Label}\" /></TextBlock>", StringComparison.Ordinal)
        .Replace("<TransitioningContentControl.ContentTemplate>", "<TransitioningContentControl.PageTransition><CrossFade Duration=\"0:0:0.2\" /></TransitioningContentControl.PageTransition><TransitioningContentControl.ContentTemplate>", StringComparison.Ordinal);

    [Fact]
    [Trait("AC", "ENGINE-1000")]
    public async Task ABoundContentItsTemplateShowsIsPlannedWhileItIsNullAsync()
    {
        Delivery none = new(null), express = new(new Parcel(true, "fast")), slow = new(new Parcel(false, "slow"));
        var empty = await fixture.PlansLikeAvaloniaAsync(Body, none, express, slow);
        var full = await fixture.PlansLikeAvaloniaAsync(Body, express, none, slow);
        var nothing = EngineFixture.Body(empty, none);
        await fixture.PlansLikeAvaloniaAsync(Transitioning, express, slow);
        await fixture.PlansLikeAvaloniaAsync(Charted, ChartBoard.Drawn());

        Assert.Equal(nothing, EngineFixture.Body(full, none));
        Assert.DoesNotContain("<svg", nothing, StringComparison.Ordinal);
        Assert.Contains(">fast<", EngineFixture.Body(empty, express), StringComparison.Ordinal);
        Assert.Contains("<path", EngineFixture.Body(empty, express), StringComparison.Ordinal);
        Assert.DoesNotContain("<path", EngineFixture.Body(empty, slow), StringComparison.Ordinal);
    }
}
