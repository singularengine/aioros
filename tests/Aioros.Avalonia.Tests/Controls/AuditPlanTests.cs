using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>Bindings the lab's audit of 2026-12-26 found sending Wavelength's, Kinship's, Forge's, Helpdesk's and Chorus's pages to the engine.</summary>
public sealed class AuditPlanTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "BUTTONS-331")]
    public async Task ASplitOrDropDownButtonsBoundTextFollowsTheModelAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" Spacing="10">
              <SplitButton Content="{Binding Label}" Command="{Binding StartCommand}">
                <SplitButton.Flyout><MenuFlyout><MenuItem Header="Remove from this device" /></MenuFlyout></SplitButton.Flyout>
              </SplitButton>
              <DropDownButton Content="{Binding Label}">
                <DropDownButton.Flyout><MenuFlyout><MenuItem Header="Copy link" /></MenuFlyout></DropDownButton.Flyout>
              </DropDownButton>
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Download.First, Download.Other);
        var other = EngineFixture.Body(planned, Download.Other);

        Assert.Equal(2, other.Split("Downloaded · 42 MB").Length - 1);
        Assert.DoesNotContain(">Download<", other, StringComparison.Ordinal);
    }
}
