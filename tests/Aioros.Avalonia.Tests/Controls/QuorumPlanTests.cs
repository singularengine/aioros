using System.Collections.Immutable;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class QuorumPlanTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-205")]
    public async Task ColumnsThatShareASizeGroupAcrossABoundListKeepThePlanAsync()
    {
        const string Columns = """<Grid.ColumnDefinitions><ColumnDefinition Width="Auto" SharedSizeGroup="Party" /><ColumnDefinition Width="*" /><ColumnDefinition Width="Auto" SharedSizeGroup="Seats" /><ColumnDefinition Width="Auto" SharedSizeGroup="Vote" /></Grid.ColumnDefinitions>""";
        const string Body = $$"""
            <StackPanel Grid.IsSharedSizeScope="True" Width="420" Spacing="6" HorizontalAlignment="Left">
              <Grid>{{Columns}}<TextBlock Text="Party" /><TextBlock Grid.Column="2" Text="Seats" Margin="8,0" /><TextBlock Grid.Column="3" Text="Vote" /></Grid>
              <ItemsControl ItemsSource="{Binding Parties}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:PartyTally">
                    <Grid>{{Columns}}
                      <TextBlock Text="{Binding Name}" />
                      <TextBlock Grid.Column="2" Text="{Binding Seats}" Margin="8,0" />
                      <TextBlock Grid.Column="3" Text="{Binding Vote, StringFormat='{}{0:P1}'}" />
                    </Grid>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Night.Early, Night.Late);
        var body = EngineFixture.Body(planned, Night.Late);
        string[] texts = ["Seats", "31", "15", "5", "Vote", "40.5%", "25.1%", "11.8%", "Meridian League"];
        var desktop = Placed((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 500, 200), Night.Late)).Texts, texts);
        var web = Placed(await BrowserLayout.TextsAsync(planned, body, 500, 200, [Aioros.Targets.Ssr.Documents.ShareScript.Bytes]), texts);

        Assert.Contains("data-aioros-share", body, StringComparison.Ordinal);
        Assert.All(desktop.Zip(web), pair => Assert.True(Math.Abs(pair.First.X - pair.Second.X) <= 2 && Math.Abs(pair.First.Y - pair.Second.Y) <= 2, $"{pair.First.Text}: the desktop at {pair.First.X:0},{pair.First.Y:0}, the web at {pair.Second.X:0},{pair.Second.Y:0}"));
    }

    [Fact]
    [Trait("AC", "ENGINE-851")]
    public async Task AMultiBindingWithAnXStaticArgumentReadsItAsAConstantAsync()
    {
        const string Body = """
            <StackPanel>
              <TextBlock>
                <TextBlock.Text>
                  <MultiBinding StringFormat="{}{0} of {1} seats declared · {2} needed to govern">
                    <Binding Path="Declared" />
                    <Binding Source="{x:Static m:Tallies.Total}" />
                    <Binding Source="{x:Static m:Tallies.Majority}" />
                  </MultiBinding>
                </TextBlock.Text>
              </TextBlock>
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Night.Early, Night.Late);
        var unkept = await fixture.CompileAsync(Body.Replace("m:Tallies.Majority", "m:Tallies.Home", StringComparison.Ordinal), Night.Early);

        Assert.Contains(">51 of 61 seats declared · 31.5 needed to govern<", EngineFixture.Body(planned, Night.Late), StringComparison.Ordinal);
        Assert.False(unkept.Reusable);
        Assert.Contains("TextBlock.Text", unkept.Failure, StringComparison.Ordinal);
        Assert.Contains("Uri", unkept.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-852")]
    public async Task ATextsFallbackValueAndTargetNullValueAreWrittenFromThePlanAsync()
    {
        const string Body = """
            <StackPanel>
              <TextBlock Text="{Binding Calls[0], FallbackValue='No district called yet'}" />
              <TextBlock Text="{CompiledBinding Feed^.Calls[0], FallbackValue='No district called yet'}" />
              <TextBlock Text="{Binding Winner, TargetNullValue='No majority yet'}" />
              <TextBlock Text="{Binding Lead.Name, FallbackValue='No lead'}" />
              <TextBlock Text="{Binding Count, StringFormat='{}{0}% counted', FallbackValue='Not counting', TargetNullValue='Counting soon'}" />
              <TextBlock Text="{Binding Note^, TargetNullValue='No note'}" />
            </StackPanel>
            """;
        await fixture.PlansLikeAvaloniaAsync(Body, Night.Early, Night.Late);
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Night.Late, Night.Early);

        Assert.Contains(">No district called yet<", EngineFixture.Body(planned, Night.Early), StringComparison.Ordinal);
        Assert.Contains(">Counting soon<", EngineFixture.Body(planned, Night.Early), StringComparison.Ordinal);
        Assert.Contains(">92% counted<", EngineFixture.Body(planned, Night.Late), StringComparison.Ordinal);
    }

    private static ImmutableArray<LaidOutText> Placed(ImmutableArray<LaidOutText> laidOut, string[] texts) =>
        [.. texts.Select(text => laidOut.FirstOrDefault(laid => laid.Text == text) is { Text: not null } found ? found : new LaidOutText(text, double.NaN, double.NaN, 0, 0))];
}
