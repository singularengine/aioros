using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class RepeaterTraceTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-884")]
    public async Task ARepeaterAContainerQueryTracesIsLaidOutAsAResizedWindowLaysItOutAsync()
    {
        var model = new Meters(0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9);
        var page = await fixture.CompileAsync("""
            <DockPanel Container.Name="shelf" Container.Sizing="Width">
              <DockPanel.Styles>
                <ContainerQuery Name="shelf" Query="max-width:640">
                  <Style Selector="ItemsRepeater.shelf"><Setter Property="Margin" Value="16,0,16,20" /></Style>
                </ContainerQuery>
              </DockPanel.Styles>
              <ScrollViewer>
                <ItemsRepeater Classes="shelf" ItemsSource="{Binding Items}">
                  <ItemsRepeater.Layout><UniformGridLayout MinItemWidth="250" MinItemHeight="150" MinColumnSpacing="14" MinRowSpacing="14" ItemsStretch="Fill" /></ItemsRepeater.Layout>
                  <ItemsRepeater.ItemTemplate><DataTemplate x:DataType="m:Meter"><Border><TextBlock Text="{Binding Level}" /></Border></DataTemplate></ItemsRepeater.ItemTemplate>
                </ItemsRepeater>
              </ScrollViewer>
            </DockPanel>
            """, model);
        var html = EngineFixture.Body(page, model);

        Assert.True(page.Reusable, page.Failure);
        Assert.All(model.Items, meter => Assert.Contains(">" + meter.Level.ToString(System.Globalization.CultureInfo.CurrentCulture) + "<", html, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "ENGINE-888")]
    public async Task ARepeaterThePageWroteLaysOutAgainWhenAPostReplacesItsItemsAsync()
    {
        const string Body = """
            <DockPanel Container.Name="shelf" Container.Sizing="Width">
              <DockPanel.Styles>
                <ContainerQuery Name="shelf" Query="max-width:640">
                  <Style Selector="ItemsRepeater"><Setter Property="Margin" Value="16,0,16,20" /></Style>
                </ContainerQuery>
              </DockPanel.Styles>
              <WrapPanel DockPanel.Dock="Top">
                <TextBox Text="{Binding Search}" />
                <ComboBox ItemsSource="{Binding Choices}" SelectedIndex="{Binding Pick}" />
              </WrapPanel>
              <ScrollViewer>
                <ItemsRepeater ItemsSource="{Binding Shown}">
                  <ItemsRepeater.Layout><UniformGridLayout MinItemWidth="250" MinItemHeight="150" MinColumnSpacing="14" MinRowSpacing="14" ItemsStretch="Fill" /></ItemsRepeater.Layout>
                  <ItemsRepeater.ItemTemplate><DataTemplate x:DataType="x:String"><Border><TextBlock Text="{Binding}" /></Border></DataTemplate></ItemsRepeater.ItemTemplate>
                </ItemsRepeater>
              </ScrollViewer>
            </DockPanel>
            """;
        var model = new GameShelf();
        var outcome = await fixture.PostInOrderAsync(Body, model, ("f1", "1"));
        var html = EngineFixture.Body(outcome.Page!, model);

        Assert.Equal(PostStatus.Rendered, outcome.Status);
        Assert.Equal(8, model.Shown.Count);
        Assert.Contains(">Hanabi<", html, StringComparison.Ordinal);
        Assert.DoesNotContain(">Azul<", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-885")]
    public async Task ALayoutThatThrowsWhileAContainerQueryIsTracedIsAPlanMissThatNamesItsPlaceAsync()
    {
        var page = await fixture.CompileAsync("""
            <Border Width="800" HorizontalAlignment="Left" Container.Name="wide" Container.Sizing="Width">
              <Border.Styles>
                <ContainerQuery Name="wide" Query="max-width:640">
                  <Style Selector="TextBlock.shown"><Setter Property="Foreground" Value="Red" /></Style>
                </ContainerQuery>
              </Border.Styles>
              <m:NarrowFault><TextBlock Classes="shown" Text="Still here" /></m:NarrowFault>
            </Border>
            """);
        var html = EngineFixture.Body(page);

        Assert.Contains("Still here", html, StringComparison.Ordinal);
        Assert.False(page.Reusable);
        Assert.Matches("^the layout threw as the container query wide was traced at [0-9]+px: InvalidOperationException in NarrowFault.MeasureOverride: narrower than 700$", page.Failure);
        Assert.Equal(3, page.FailureAt?.Line);
    }
}
