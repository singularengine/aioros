using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Pages;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the lab's control batch 5 found: Dojo, Press, Winch, Peal.</summary>
public sealed class BatchFiveTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ITEMS-381")]
    public async Task AGridWhoseListAPostReplacedDropsItsSelectionAsync()
    {
        const string Body = """
            <StackPanel>
              <ComboBox ItemsSource="{Binding Groups}" SelectedIndex="{Binding Group}" />
              <Button Content="Refresh" Command="{Binding RefreshCommand}" />
              <DataGrid ItemsSource="{Binding Shown}" SelectedItem="{Binding Selected}" IsReadOnly="True" AutoGenerateColumns="False" Height="200">
                <DataGrid.Columns>
                  <DataGridTextColumn Header="Runner" Binding="{Binding Name}" x:DataType="m:Finisher" />
                </DataGrid.Columns>
              </DataGrid>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Grading());
        var html = EngineFixture.Body(page, new Grading());
        var written = PostedForms.Of(html);
        var combo = Names.Fields(html)[0];
        var press = ImmutableDictionary<string, string>.Empty.Add("_btn", Regex.Match(html, "name=\"_btn\" value=\"([^\"]+)\"").Groups[1].Value)
            .Add("_shape", Regex.Match(html, "name=\"_shape\" value=\"([^\"]*)\"").Groups[1].Value);
        var changed = written.SetItem(combo, "1").SetItem("_chg", combo[1..]);
        async Task<Finisher?> EngineAsync(ImmutableDictionary<string, string> form)
        {
            var model = new Grading();
            await fixture.PostAsync(Body, model, [.. form.Select(static field => (field.Key, field.Value))]);
            return model.Selected;
        }

        async Task<Finisher?> PlannedAsync(ImmutableDictionary<string, string> form)
        {
            var model = new Grading();
            Assert.Equal(PostStatus.Rendered, await PlanForms.ApplyAsync(page.Plan, [model], form, new Plans.AdapterSlotResolver()));
            return model.Selected;
        }

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal("Abe", new Grading().Selected?.Name);
        Assert.Equal<string?>([null, null, null, null], [(await EngineAsync(changed))?.Name, (await EngineAsync(press))?.Name, (await PlannedAsync(changed))?.Name, (await PlannedAsync(press))?.Name]);
    }

    [Fact]
    [Trait("AC", "RANGES-182")]
    public async Task ASnappingSliderKeepsAValueOffItsTicksUntilTheVisitorMovesItAsync()
    {
        const string Snapping = "Minimum=\"0\" Maximum=\"30\" TickFrequency=\"5\" IsSnapToTickEnabled=\"True\" Width=\"300\"";
        var bound = EngineFixture.Body(await fixture.CompileAsync($"<Slider {Snapping} Value=\"{{Binding Speed}}\" />", new Winds()), new Winds());
        var model = new Winds();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/winch", "Winched", _ => model));
        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await browser.NewPageAsync();
        await tab.GotoAsync(PageServer.Address(app) + "/winch");
        const string Range = "input[type=range]";
        var held = await tab.InputValueAsync(Range);
        var moved = new List<string>();
        async Task MoveAsync(Func<Task> move)
        {
            await tab.RunAndWaitForResponseAsync(move, static response => response.Request.Method == "POST");
            moved.Add(await tab.InputValueAsync(Range) + " " + model.Speed.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        await tab.FocusAsync(Range);
        foreach (var key in (string[])["ArrowRight", "ArrowLeft", "ArrowLeft", "PageUp"])
        {
            await MoveAsync(() => tab.Keyboard.PressAsync(key));
        }

        foreach (var to in (string[])["12.4", "12.5", "29"])
        {
            await MoveAsync(() => tab.EvaluateAsync("v => { const r = document.querySelector('input[type=range]'); r.value = v; r.dispatchEvent(new Event('input', { bubbles: true })); r.dispatchEvent(new Event('change', { bubbles: true })); }", to));
        }

        Assert.Matches("<input type=\"range\"[^>]* step=\"any\" value=\"12\"[^>]* data-aioros-tick=\"5\" data-aioros-small=\"1\" data-aioros-large=\"10\"", bound);
        Assert.Equal("12", held);
        Assert.Equal(["15 15", "10 10", "5 5", "15 15", "10 10", "15 15", "30 30"], moved);
    }

    [Fact]
    [Trait("AC", "BUTTONS-338")]
    public async Task AButtonSpinnersContentTakesTheRoomItsTemplateLeavesItAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="10" HorizontalAlignment="Left">
              <ButtonSpinner Width="120" ButtonSpinnerLocation="Right" AllowSpin="True">
                <TextBlock Text="12800" FontSize="18" FontWeight="Bold" Margin="12,4" />
              </ButtonSpinner>
              <ButtonSpinner Width="120" ButtonSpinnerLocation="Right" AllowSpin="True">
                <TextBlock Text="7" HorizontalAlignment="Center" />
              </ButtonSpinner>
              <ButtonSpinner ButtonSpinnerLocation="Right" AllowSpin="True">
                <TextBlock Text="Twelve crates" FontSize="18" FontWeight="Bold" Margin="12,4" />
              </ButtonSpinner>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = await fixture.CaptureAsync(Body, null, 260, 170);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 260, 170);

        Assert.InRange(Pixels.Differing(desktop, web, 260, 170), 0, 0.02);
    }

    [Fact]
    [Trait("AC", "ENGINE-993")]
    public async Task ACommandParameterGivenAsAnEnumMemberIsPlannedAsync()
    {
        Aioros.Runtime.Slots.PlanTypes.Register([new Aioros.Runtime.Slots.PlanType(typeof(Wind).FullName!, static () => typeof(Wind))]);
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Button Content="East" Command="{Binding SetWindCommand}" CommandParameter="{x:Static m:Wind.East}" />
              <Button Content="West" Command="{Binding SetWindCommand}" CommandParameter="{x:Static m:Wind.West}" />
            </StackPanel>
            """, new Weather());
        var unlisted = await fixture.CompileAsync("""<Button Content="Strong" Command="{Binding SetGustCommand}" CommandParameter="{x:Static m:Gust.Strong}" />""", new Weather());
        var html = EngineFixture.Body(page, new Weather());
        var east = Regex.Match(html, "<button type=\"submit\" name=\"_btn\" value=\"([^\"]+)\"([^>]*)>(?:<[^>]*>)*East");
        var west = Regex.Match(html, "<button type=\"submit\" name=\"_btn\" value=\"[^\"]+\"([^>]*)>(?:<[^>]*>)*West");
        var model = new Weather();
        var status = await PlanForms.ApplyAsync(page.Plan, [model], PostedForms.Of(html).Add("_btn", east.Groups[1].Value), new Plans.AdapterSlotResolver());

        Assert.True(page.Reusable, page.Failure);
        Assert.DoesNotContain("disabled", east.Groups[2].Value, StringComparison.Ordinal);
        Assert.Contains("disabled", west.Groups[1].Value, StringComparison.Ordinal);
        Assert.Equal((PostStatus.Rendered, Wind.East), (status, model.Wind));
        Assert.False(unlisted.Reusable);
        Assert.Contains("parameter the plan cannot follow", unlisted.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-240")]
    public async Task ATranslucentControlBlendsItsContentOverItsOwnDimmedFillAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="10" HorizontalAlignment="Left">
              <StackPanel.Styles>
                <Style Selector="ToggleButton.bell">
                  <Setter Property="Opacity" Value="0.55" />
                  <Setter Property="Padding" Value="10,8" />
                </Style>
                <Style Selector="ToggleButton.bell:checked">
                  <Setter Property="Opacity" Value="1" />
                </Style>
              </StackPanel.Styles>
              <ToggleButton Classes="bell">
                <StackPanel Orientation="Horizontal" Spacing="8">
                  <Border Background="#E9E5F0" CornerRadius="10" Width="60" Height="36" />
                  <TextBlock Text="Amy" VerticalAlignment="Center" />
                </StackPanel>
              </ToggleButton>
              <ToggleButton Classes="bell" IsChecked="True">
                <StackPanel Orientation="Horizontal" Spacing="8">
                  <Border Background="#E9E5F0" CornerRadius="10" Width="60" Height="36" />
                  <TextBlock Text="Bob" VerticalAlignment="Center" />
                </StackPanel>
              </ToggleButton>
              <Border Opacity="0.5" Background="Teal" Width="60" Height="16" HorizontalAlignment="Left" />
              <Slider Minimum="0" Maximum="100" Value="80" Width="200" HorizontalAlignment="Left" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var html = EngineFixture.Body(page);
        var desktop = await fixture.CaptureAsync(Body, null, 300, 220);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 300, 220);

        Assert.Equal(2, Regex.Count(html, "class=\"[^\"]*\\bao\\b"));
        Assert.Matches("\\.k[0-9a-f]+\\{[^}]*opacity:0\\.5;[^}]*background:#008080", page.Css);
        Assert.InRange(Pixels.Differing(desktop, web, 300, 220), 0, 0.03);
        Assert.All([(50, 37), (40, 188)], point => Assert.Equal(Pixels.At(desktop, point.Item1, point.Item2), Pixels.At(web, point.Item1, point.Item2), static (first, second) => Math.Abs(first.R - second.R) <= 4 && Math.Abs(first.G - second.G) <= 4 && Math.Abs(first.B - second.B) <= 4));
    }
}
