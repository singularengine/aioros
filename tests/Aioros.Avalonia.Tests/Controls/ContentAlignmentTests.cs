using System.Collections.Immutable;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class ContentAlignmentTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "BUTTONS-357")]
    public async Task ACheckBoxAndARadioButtonPlaceTheirContentByItsContentAlignmentAsync()
    {
        const string body = """
            <StackPanel Margin="10" Spacing="8" HorizontalAlignment="Left">
              <StackPanel.Resources>
                <ControlTheme x:Key="padded" TargetType="CheckBox" BasedOn="{StaticResource {x:Type CheckBox}}"><Setter Property="Padding" Value="14,6" /></ControlTheme>
              </StackPanel.Resources>
              <CheckBox Height="60" VerticalContentAlignment="Top" Content="Check top" />
              <CheckBox Height="60" VerticalContentAlignment="Bottom" Content="Check bottom" />
              <CheckBox Height="60" VerticalContentAlignment="Stretch" Content="Check stretch" />
              <CheckBox Height="60" Content="Check center" />
              <CheckBox Height="60" IsThreeState="True" VerticalContentAlignment="Bottom" Content="Three bottom" />
              <RadioButton Height="60" GroupName="a" VerticalContentAlignment="Top" Content="Radio top" />
              <RadioButton Height="60" GroupName="b" VerticalContentAlignment="Bottom" Content="Radio bottom" />
              <RadioButton Height="60" GroupName="c" VerticalContentAlignment="Stretch" Content="Radio stretch" />
              <CheckBox Height="60" Theme="{StaticResource padded}" VerticalContentAlignment="Top" Content="Check padded" />
            </StackPanel>
            """;
        await SamePlacesAsync(body, 400, 700, "Check top", "Check bottom", "Check stretch", "Check center", "Three bottom", "Radio top", "Radio bottom", "Radio stretch", "Check padded");

        var desktop = Mark((await fixture.CaptureInAsync(body, new CaptureOptions("light", 400, 700))).Png);
        var web = Mark(await BrowserLayout.ScreenshotAsync(await fixture.CompileAsync(body), 400, 700));
        Assert.True(desktop.First > 0 && Math.Abs(desktop.First - web.First) <= 2 && Math.Abs(desktop.Last - web.Last) <= 2, $"the padded box's mark: the desktop on rows {desktop}, the web on {web}");
    }

    private static (int First, int Last) Mark(byte[] png)
    {
        var rows = Enumerable.Range(554, 60).Where(y => Pixels.Dark(png, 10, y, 20, 1) > 0).ToList();
        return rows.Count == 0 ? (0, 0) : (rows[0], rows[^1]);
    }

    [Fact]
    [Trait("AC", "BUTTONS-358")]
    public async Task AToggleSwitchPlacesItsOnAndOffTextsByItsContentAlignmentAsync()
    {
        await SamePlacesAsync("""
            <StackPanel Margin="10" Spacing="8" HorizontalAlignment="Left">
              <ToggleSwitch IsChecked="True" VerticalContentAlignment="Top" OnContent="On top" OffContent="Off" />
              <ToggleSwitch IsChecked="True" VerticalContentAlignment="Bottom" OnContent="On bottom" OffContent="Off" />
              <ToggleSwitch IsChecked="True" VerticalContentAlignment="Stretch" OnContent="On stretch" OffContent="Off" />
              <ToggleSwitch IsChecked="True" VerticalContentAlignment="Top" Content="Header top" OnContent="On under" OffContent="Off" />
              <ToggleSwitch IsChecked="True" VerticalContentAlignment="Bottom" Content="Header bottom" OnContent="On below" OffContent="Off" />
            </StackPanel>
            """, 400, 500, "On top", "On bottom", "On stretch", "Header top", "On under", "Header bottom", "On below");
    }

    [Fact]
    [Trait("AC", "BUTTONS-359")]
    public async Task ALinkButtonPlacesItsContentByItsContentAlignmentAsync()
    {
        await SamePlacesAsync("""
            <StackPanel Margin="10" Spacing="8" HorizontalAlignment="Left">
              <HyperlinkButton Height="40" Content="Link default" />
              <HyperlinkButton Height="40" VerticalContentAlignment="Center" Content="Link center" />
              <HyperlinkButton Height="40" VerticalContentAlignment="Bottom" Content="Link bottom" />
              <HyperlinkButton MinHeight="70" Content="Link tall" />
            </StackPanel>
            """, 400, 300, "Link default", "Link center", "Link bottom", "Link tall");
    }

    [Fact]
    [Trait("AC", "BUTTONS-360")]
    public async Task DropDownSplitAndSpinnerButtonsPlaceTheirContentByItsContentAlignmentAsync()
    {
        await SamePlacesAsync("""
            <StackPanel Margin="10" Spacing="8" HorizontalAlignment="Left">
              <DropDownButton Height="40" VerticalContentAlignment="Top" Content="Drop top" />
              <DropDownButton Height="40" VerticalContentAlignment="Bottom" Content="Drop bottom" />
              <SplitButton Height="40" VerticalContentAlignment="Top" Content="Split top" />
              <SplitButton Height="40" VerticalContentAlignment="Stretch" Content="Split stretch" />
              <ToggleSplitButton Height="40" VerticalContentAlignment="Bottom" Content="Toggle bottom" />
              <ButtonSpinner Height="60" Content="Spin center" />
              <ButtonSpinner Height="60" VerticalContentAlignment="Bottom" Content="Spin bottom" />
            </StackPanel>
            """, 400, 500, "Drop top", "Drop bottom", "Split top", "Split stretch", "Toggle bottom", "Spin center", "Spin bottom");
    }

    [Fact]
    [Trait("AC", "BUTTONS-361")]
    public async Task AButtonSpinnerPlacesItsContentAcrossAndKeepsATextOnOneLineAsync()
    {
        await SamePlacesAsync("""
            <StackPanel Margin="10" Spacing="8" HorizontalAlignment="Left">
              <ButtonSpinner Width="200" HorizontalContentAlignment="Center" Content="Spin middle" />
              <ButtonSpinner Width="200" HorizontalContentAlignment="Right" Content="Spin right" />
              <ButtonSpinner Width="150" Height="60" Content="A label long enough to overflow the spinner at its width" />
            </StackPanel>
            """, 400, 300, "Spin middle", "Spin right", "A label long enough to overflow the spinner at its width");
    }

    [Fact]
    [Trait("AC", "ITEMS-391")]
    public async Task AComboBoxPlacesItsSelectedItemByItsContentAlignmentAsync()
    {
        string[] placed = ["Top", "Bottom", "Stretch", "Center"];
        var body = $"""
            <StackPanel Margin="10" Spacing="8" Width="200" HorizontalAlignment="Left">
              {string.Concat(placed.Select(static place => $"<ComboBox Height=\"40\" HorizontalAlignment=\"Stretch\" VerticalContentAlignment=\"{place}\" SelectedIndex=\"0\"><ComboBoxItem Content=\"Item {place}\" /></ComboBox>"))}
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(body);
        var desktop = (await fixture.CaptureInAsync(body, new CaptureOptions("light", 300, 260))).Png;
        var web = await BrowserLayout.ScreenshotAsync(page, 300, 260);

        Assert.All(placed.Select(static (place, index) => (place, Top: 10 + (index * 48))), combo =>
        {
            var (desktopInk, webInk) = (Ink(desktop, combo.Top), Ink(web, combo.Top));
            Assert.True(desktopInk.First > 0 && Math.Abs(desktopInk.First - webInk.First) <= 2 && Math.Abs(desktopInk.Last - webInk.Last) <= 2, $"{combo.place}: the desktop's text on rows {desktopInk}, the web's on {webInk}");
        });
    }

    [Fact]
    [Trait("AC", "ITEMS-392")]
    public async Task AComboBoxKeepsItsSelectedItemsTextOnOneLineAsync()
    {
        const string body = """
            <StackPanel Margin="10" Width="200" HorizontalAlignment="Left">
              <ComboBox Height="70" HorizontalAlignment="Stretch" VerticalContentAlignment="Top" SelectedIndex="0"><ComboBoxItem Content="A label long enough to overflow the combo box at its width" /></ComboBox>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(body);
        var desktop = Ink((await fixture.CaptureInAsync(body, new CaptureOptions("light", 300, 120))).Png, 10, 64);
        var web = Ink(await BrowserLayout.ScreenshotAsync(page, 300, 120), 10, 64);

        Assert.True(desktop.First > 0 && Math.Abs(desktop.First - web.First) <= 2 && Math.Abs(desktop.Last - web.Last) <= 2, $"the desktop's text on rows {desktop}, the web's on {web}");
    }

    private static (int First, int Last) Ink(byte[] png, int top, int height = 34)
    {
        var rows = Enumerable.Range(top + 3, height).Where(y => Pixels.Dark(png, 24, y, 120, 1) > 0).ToList();
        return rows.Count == 0 ? (0, 0) : (rows[0], rows[^1]);
    }

    private async Task SamePlacesAsync(string body, int width, int height, params string[] texts)
    {
        var page = await fixture.CompileAsync(body);
        var desktop = Placed((await fixture.CaptureInAsync(body, new CaptureOptions("light", width, height))).Texts, texts);
        var web = Placed(await BrowserLayout.TextsAsync(page, width, height), texts);

        Assert.Equal(desktop.Select(static text => text.Text), web.Select(static text => text.Text));
        Assert.All(desktop.Zip(web), pair => Assert.True(Math.Abs(pair.First.X - pair.Second.X) <= 2 && Math.Abs(pair.First.Y - pair.Second.Y) <= 2, $"{pair.First.Text}: the desktop at {pair.First.X:0.#},{pair.First.Y:0.#}, the web at {pair.Second.X:0.#},{pair.Second.Y:0.#}"));
    }

    private static ImmutableArray<LaidOutText> Placed(ImmutableArray<LaidOutText> laidOut, string[] texts) =>
        [.. texts.Select(text => laidOut.FirstOrDefault(laid => laid.Text == text) is { Text: not null } found ? found : new LaidOutText(text, double.NaN, double.NaN, 0, 0))];
}
