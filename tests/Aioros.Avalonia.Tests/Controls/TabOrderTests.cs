using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class TabOrderTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "FOCUS-54")]
    public async Task TabFollowsTheTabIndexAPageSetsAndEntersAOnceContainerOnceAsync()
    {
        const string Body = """
            <StackPanel Spacing="8" Margin="10">
              <StackPanel Orientation="Horizontal" KeyboardNavigation.TabNavigation="Once">
                <Button Content="AutoSum" TabIndex="3" />
                <Button Content="Clear" TabIndex="3" />
              </StackPanel>
              <TextBox Text="Name" TabIndex="0" />
              <TextBox Text="Formula" TabIndex="1" />
              <DataGrid ItemsSource="{Binding Items}" TabIndex="2" Height="120" IsReadOnly="True" AutoGenerateColumns="False">
                <DataGrid.Columns>
                  <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*" x:DataType="m:GridItem" />
                </DataGrid.Columns>
              </DataGrid>
              <Button Content="Last" />
            </StackPanel>
            """;
        var model = new GridShelf();
        var page = await fixture.CompileAsync(Body, model);
        await using var browser = await DataGridTests.LaunchAsync();
        var tab = await BrowserLayout.ShowAsync(browser.Browser, page, EngineFixture.Body(page, model), new() { ViewportSize = new() { Width = 800, Height = 600 } });
        var focused = new List<string>();
        for (var press = 0; press < 6; press++)
        {
            await tab.Keyboard.PressAsync("Tab");
            focused.Add(await tab.EvaluateAsync<string>("() => { const a = document.activeElement; return a === document.body ? 'body' : a.matches('[data-aioros-grid]') ? 'grid' : a.matches('input,textarea') ? a.value : a.textContent.trim() }"));
        }

        Assert.Equal(["Name", "Formula", "grid", "AutoSum", "Last", "body"], focused);
    }
}
