using System.Collections.Immutable;
using Aioros.Avalonia.Plans;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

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

    [Fact]
    [Trait("AC", "ENGINE-972")]
    public async Task APostThatChangesAFieldInsideAFlyoutIsLeftToTheEngineAsync()
    {
        const string Body = """
            <StackPanel>
              <CheckBox Content="Red" IsChecked="{Binding Red}" />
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
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Choices());
        var shown = EngineFixture.Body(page, new Choices());
        var picked = Changed(Names.Form(shown, ("f0", "on"), ("f1", "2")), Names.Form(shown, ("f1", "2")).Keys.Single());
        var cleared = Changed(Names.Form(shown, ("f1", "1")), Names.Form(shown, ("f0", "on")).Keys.Single());
        var engined = new Choices();
        var engine = await fixture.Engine.PostXamlAsync(ControlHarness.Xaml(Body, nameof(Choices)), [engined], picked, [], "light", TestContext.Current.CancellationToken, planAnswers: true);

        Assert.StartsWith("it changes a field inside a flyout, which its answer writes open: f", PlanForms.Refusal(page.Plan, [new Choices()], picked, new AdapterSlotResolver()), StringComparison.Ordinal);
        Assert.Null(await PlanForms.ApplyAsync(page.Plan, [new Choices()], picked, new AdapterSlotResolver()));
        Assert.Contains(" data-aioros-open", EngineFixture.Body(engine.Page!, engined), StringComparison.Ordinal);
        Assert.Null(PlanForms.Refusal(page.Plan, [new Choices()], cleared, new AdapterSlotResolver()));
    }

    private static ImmutableDictionary<string, string> Changed(ImmutableDictionary<string, string> form, string field) =>
        form.SetItem(PlanForms.ChangeField, field[1..]);
}
