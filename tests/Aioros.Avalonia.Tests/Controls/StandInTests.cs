using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Avalonia;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class StandInTests(EngineFixture fixture)
{
    private static string Traces(string type) => $$"""
        <ItemsControl ItemsSource="{Binding Traces}">
          <ItemsControl.ItemTemplate>
            <DataTemplate x:DataType="m:{{type}}">
              <StackPanel>
                <TextBlock Text="{Binding Name}" />
                <Canvas Width="40" Height="20"><Polyline Points="{Binding Line}" Stroke="Red" /></Canvas>
              </StackPanel>
            </DataTemplate>
          </ItemsControl.ItemTemplate>
        </ItemsControl>
        """;

    [Fact]
    [Trait("AC", "ENGINE-1010")]
    public async Task AnEmptyListWhoseItemsTakeAListInterfaceLearnsItsTemplateAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync(Traces(nameof(LoadTrace)), new LoadBoard(), new LoadBoard { Traces = [new LoadTrace("CPU", [new Point(0, 10), new Point(40, 2)])] });

        Assert.True(page.Reusable, page.Failure);
    }

    [Fact]
    [Trait("AC", "ENGINE-1011")]
    public async Task AStandInTheTemplateCannotLayOutNamesTheCauseAsync()
    {
        var page = await fixture.CompileAsync(Traces(nameof(RawTrace)), new RawBoard());

        Assert.False(page.Reusable);
        Assert.Contains("the ItemsControl is empty as the page is compiled, so the plan lays it out with a stand-in RawTrace made of empty values to learn its item template, and that layout threw ArgumentNullException in AvaloniaList`1..ctor (Value cannot be null. (Parameter 'collection'))", page.Failure, StringComparison.Ordinal);
        Assert.DoesNotContain("<polyline", EngineFixture.Body(page, new RawBoard()), StringComparison.Ordinal);
    }
}
