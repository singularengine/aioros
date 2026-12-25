using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class LabLiveTests(EngineFixture fixture)
{
    private const string GradedBody = """
        <StackPanel>
          <Button Content="Again" Command="{Binding GradeCommand}"><Button.CommandParameter><x:Int32>1</x:Int32></Button.CommandParameter></Button>
          <Button Content="Hard" Command="{Binding GradeCommand}"><Button.CommandParameter><x:Int32>2</x:Int32></Button.CommandParameter></Button>
          <Button Content="Good" Command="{Binding GradeCommand}"><Button.CommandParameter><x:Int32>3</x:Int32></Button.CommandParameter></Button>
        </StackPanel>
        """;

    [Fact]
    [Trait("AC", "ENGINE-781")]
    public async Task AButtonWhoseParameterIsANumberKeepsThePlanAndPostsItAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync(GradedBody, new Graded());
        var html = EngineFixture.Body(page, new Graded());
        var model = new Graded();
        var hard = Regex.Match(html, "name=\"_btn\" value=\"([^\"]+)\"[^>]*>Hard<").Groups[1].Value;

        var status = await PlanForms.ApplyAsync(page.Plan, [model], System.Collections.Immutable.ImmutableDictionary<string, string>.Empty.Add("_btn", hard), new Plans.AdapterSlotResolver());

        Assert.True(page.Reusable, page.Failure);
        Assert.Matches("<button [^>]*disabled[^>]*>Good<", html);
        Assert.DoesNotMatch("<button [^>]*disabled[^>]*>Hard<", html);
        Assert.Equal(PostStatus.Rendered, status);
        Assert.Equal([2], model.Grades);
    }

    [Fact]
    [Trait("AC", "MEDIA-257")]
    public async Task AnArcWhoseAnglesTheModelBindsKeepsThePlanAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync("""
            <StackPanel>
              <Arc Width="120" Height="120" Stroke="Teal" StrokeThickness="12" StartAngle="-90" SweepAngle="{Binding Sweep}" />
              <Arc Width="60" Height="40" Stroke="Navy" StrokeThickness="3" StartAngle="{Binding Start}" SweepAngle="200" />
              <Grid Width="88" Height="88"><Arc Stroke="#C04020" StrokeThickness="8" StrokeLineCap="Round" StartAngle="135" SweepAngle="{Binding Sweep}" /></Grid>
              <Arc Width="204" Height="204" StrokeThickness="14" StrokeLineCap="Round" StartAngle="-90" SweepAngle="{Binding Sweep}">
                <Arc.Stroke><LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%"><GradientStop Color="#5EE2C9" Offset="0" /><GradientStop Color="#3C8FD8" Offset="1" /></LinearGradientBrush></Arc.Stroke>
              </Arc>
            </StackPanel>
            """, new Swept { Sweep = 120 }, new Swept { Sweep = 0 }, new Swept { Sweep = 270, Start = 10 }, new Swept { Sweep = 360 }, new Swept { Sweep = -45 }, new Swept { Sweep = 200.5 });

        Assert.True(page.Reusable, page.Failure);
    }

    [Fact]
    [Trait("AC", "MEDIA-258")]
    public async Task APolylineWhosePointsAConverterGivesKeepsThePlanAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync("""
            <ItemsControl ItemsSource="{Binding Routes}">
              <ItemsControl.ItemsPanel><ItemsPanelTemplate><Canvas Width="400" Height="300" /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:Routed">
                  <Polyline Points="{Binding Route, Converter={x:Static m:Routed.Parse}}" Stroke="#1FA2A6" StrokeThickness="3" />
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """, new RouteMap { Routes = [new Routed { Route = "10,10 120,40 200,180" }, new Routed { Route = "5,250 390,20" }] }, new RouteMap { Routes = [new Routed()] }, new RouteMap());

        Assert.True(page.Reusable, page.Failure);
    }

    [Fact]
    [Trait("AC", "MEDIA-259")]
    public async Task AGeometryLearnedThroughAConverterKeepsItsGradientFillAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync("""
            <Viewbox Stretch="Uniform" Width="480"><Canvas Width="960" Height="180">
              <Path Data="{Binding From, Converter={x:Static m:NameIcons.Instance}}">
                <Path.Fill><LinearGradientBrush StartPoint="0%,0%" EndPoint="0%,100%"><GradientStop Color="#445EE2C9" Offset="0" /><GradientStop Color="#005EE2C9" Offset="1" /></LinearGradientBrush></Path.Fill>
              </Path>
              <Path Data="{Binding From, Converter={x:Static m:NameIcons.Instance}}" Stroke="#5EE2C9" StrokeThickness="3.5" StrokeLineCap="Round" StrokeJoin="Round" />
              <Ellipse Width="8" Height="8" Fill="#5EE2C9" Canvas.Left="{Binding Fade}" Canvas.Top="40" />
            </Canvas></Viewbox>
            """, new Probe("ab", "b", true, 268, 0), new Probe("ab", "c", false, 412, 0));

        Assert.True(page.Reusable, page.Failure);
    }
}
