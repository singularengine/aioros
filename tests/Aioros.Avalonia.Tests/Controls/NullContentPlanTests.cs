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

    [Fact]
    [Trait("AC", "ENGINE-1000")]
    public async Task ABoundContentItsTemplateShowsIsPlannedWhileItIsNullAsync()
    {
        Delivery none = new(null), express = new(new Parcel(true, "fast")), slow = new(new Parcel(false, "slow"));
        var empty = await fixture.PlansLikeAvaloniaAsync(Body, none, express, slow);
        var full = await fixture.PlansLikeAvaloniaAsync(Body, express, none, slow);
        var nothing = EngineFixture.Body(empty, none);

        Assert.Equal(nothing, EngineFixture.Body(full, none));
        Assert.DoesNotContain("<svg", nothing, StringComparison.Ordinal);
        Assert.Contains(">fast<", EngineFixture.Body(empty, express), StringComparison.Ordinal);
        Assert.Contains("<path", EngineFixture.Body(empty, express), StringComparison.Ordinal);
        Assert.DoesNotContain("<path", EngineFixture.Body(empty, slow), StringComparison.Ordinal);
    }
}
