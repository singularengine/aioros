using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class FlyoutRadioTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-886")]
    public async Task ARadioGroupInsideAFlyoutBindsEveryMemberOfTheGroupAsync()
    {
        var choices = new Choices();

        await fixture.PostInOrderAsync("""
            <Button Content="Log">
              <Button.Flyout>
                <Flyout>
                  <StackPanel>
                    <RadioButton GroupName="Go" Content="Small" IsChecked="{Binding Small}" />
                    <RadioButton GroupName="Go" Content="Medium" IsChecked="{Binding Medium}" />
                    <RadioButton GroupName="Go" Content="Large" IsChecked="{Binding Large}" />
                  </StackPanel>
                </Flyout>
              </Button.Flyout>
            </Button>
            """, choices, ("f0", "2"));

        Assert.Equal((false, false, true), (choices.Small, choices.Medium, choices.Large));
    }
}
