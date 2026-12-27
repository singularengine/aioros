using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class LabPlanTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-584")]
    public async Task ABoundPropertyOfAControlThatDrawsItselfIsLearnedForEachValueAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Items}">
              <ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Meter">
                  <m:LevelBar Width="100" Height="10" Level="{Binding Level}" Portions="{Binding Portions}">
                    <m:LevelBar.Transitions><Transitions><DoubleTransition Property="Level" Duration="0:0:0.9" /></Transitions></m:LevelBar.Transitions>
                  </m:LevelBar>
                </DataTemplate></ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new Meters(0.3, 0.6), new Meters(0.6, 0.3));

        Assert.Throws<PlanMissException>(() => EngineFixture.Body(planned, new Meters(0.9)));
    }

    [Fact]
    [Trait("AC", "ENGINE-585")]
    public async Task AMultiBindingOfAncestorPathsIsFollowedAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Portions}">
              <ItemsControl.Resources><m:Scaled x:Key="Scaled" /></ItemsControl.Resources>
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:Portion">
                  <TextBlock>
                    <TextBlock.Text>
                      <MultiBinding Converter="{StaticResource Scaled}"><Binding Path="Amount" /><Binding Path="$parent[UserControl].((m:Kitchen)DataContext).Servings" /></MultiBinding>
                    </TextBlock.Text>
                  </TextBlock>
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new Kitchen(), new Kitchen(2, new Portion(80, "flour"), new Portion(2, "eggs")));

        Assert.Contains(">160<", EngineFixture.Body(planned, new Kitchen(2, new Portion(80, "flour"), new Portion(2, "eggs"))), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-586")]
    public async Task ATransitioningContentControlsContentTakesTheTemplateOfItsTypeAsync()
    {
        const string Body = """
            <StackPanel>
              <StackPanel.DataTemplates>
                <DataTemplate x:DataType="m:Circle"><TextBlock Text="{Binding Radius, StringFormat='circle {0}'}" /></DataTemplate>
                <DataTemplate x:DataType="m:Square"><TextBlock Text="{Binding Label}" FontWeight="Bold" /></DataTemplate>
              </StackPanel.DataTemplates>
              <TransitioningContentControl Content="{Binding Child}" />
            </StackPanel>
            """;
        var circle = await fixture.PlansLikeAvaloniaAsync(Body, Tile.On, Tile.Off);
        var square = await fixture.PlansLikeAvaloniaAsync(Body, Tile.Off, Tile.On);

        Assert.Contains(">sq<", EngineFixture.Body(circle, Tile.Off), StringComparison.Ordinal);
        Assert.Contains(">circle 2<", EngineFixture.Body(square, Tile.On), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-587")]
    public async Task AListsSelectionBoundTwoWayIsNotWrittenWhileThePlanLearnsItsItemsAsync()
    {
        var model = new ChosenDay();
        var page = await fixture.CompileAsync("""
            <ListBox ItemsSource="{Binding Days}" SelectedIndex="{Binding Day}">
              <ListBox.Styles><Style Selector="ListBoxItem:nth-child(2)"><Setter Property="Opacity" Value="0.5" /></Style></ListBox.Styles>
              <ListBox.ItemTemplate><DataTemplate x:DataType="m:Portion"><TextBlock Text="{Binding Name}" /></DataTemplate></ListBox.ItemTemplate>
            </ListBox>
            """, model);

        Assert.True(page.Reusable, page.Failure);
        Assert.Empty(model.Written);
    }

    [Fact]
    [Trait("AC", "ENGINE-588")]
    public async Task AMultiBindingThatReadsAnElementsLayoutNamesItAsync()
    {
        const string Body = """
            <Grid x:Name="Frame" Width="200" Height="100">
              <Grid.Resources><m:SplitClip x:Key="Clip" /></Grid.Resources>
              <Border Background="Red">
                <Border.Clip>
                  <MultiBinding Converter="{StaticResource Clip}">
                    <Binding Path="Split" />
                    <Binding Path="#Frame.Bounds" />
                  </MultiBinding>
                </Border.Clip>
              </Border>
            </Grid>
            """;
        var page = await fixture.CompileAsync(Body, new ClipSplit());

        Assert.False(page.Reusable);
        Assert.Contains("Border.Clip is bound with a MultiBinding that reads #Frame.Bounds, which Avalonia's layout gives Frame at the page's size and the plan cannot know before the page is laid out", page.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-990")]
    public async Task ATabControlBoundToItsModelsTabWritesNoOtherTabBackAsync()
    {
        const string Body = """<TabControl ItemsSource="{Binding Tabs}" SelectedItem="{Binding Tab}" />""";
        var chosen = new ChosenTab("Nightly");
        var html = await fixture.HtmlAsync(Body, chosen);
        var none = new ChosenTab(null);
        await fixture.HtmlAsync(Body, none);

        Assert.Empty(chosen.Written);
        Assert.Matches("aria-selected=\"true\"[^>]*>(<[^>]*>)*Nightly", html);
        Assert.Equal(["Release"], none.Written);
    }
}
