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
    public async Task APostThatChangesAFieldInsideAListedFlyoutIsLeftToTheEngineAsync()
    {
        const string Body = """
            <StackPanel>
              <CheckBox Content="Red" IsChecked="{Binding Red}" />
              <ItemsControl ItemsSource="{Binding Rows}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Choices">
                    <Button Content="Log">
                      <Button.Flyout>
                        <Flyout><CheckBox Content="Large" IsChecked="{Binding Large}" /></Flyout>
                      </Button.Flyout>
                    </Button>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new ChoiceRows());
        var shown = EngineFixture.Body(page, new ChoiceRows());
        var picked = Changed(Names.Form(shown, ("f0", "on"), ("f1", "on")), Names.Form(shown, ("f1", "on")).Keys.Single());
        var cleared = Changed(Names.Form(shown, ("f1", "on")), Names.Form(shown, ("f0", "on")).Keys.Single());
        var engined = new ChoiceRows();
        var engine = await fixture.Engine.PostXamlAsync(ControlHarness.Xaml(Body, nameof(ChoiceRows)), [engined], picked, [], "light", TestContext.Current.CancellationToken, planAnswers: true);
        string? refusal;
        string? kept;
        PostStatus? status;
        using (LocalValues.Use())
        {
            refusal = PlanForms.Refusal(page.Plan, [new ChoiceRows()], picked, new AdapterSlotResolver());
            status = await PlanForms.ApplyAsync(page.Plan, [new ChoiceRows()], picked, new AdapterSlotResolver());
            kept = PlanForms.Refusal(page.Plan, [new ChoiceRows()], cleared, new AdapterSlotResolver());
        }

        Assert.StartsWith("it changes a field inside a flyout, which its answer writes open: f", refusal, StringComparison.Ordinal);
        Assert.Null(status);
        Assert.Contains(" data-aioros-open", EngineFixture.Body(engine.Page!, engined), StringComparison.Ordinal);
        Assert.Null(kept);
    }

    private static ImmutableDictionary<string, string> Changed(ImmutableDictionary<string, string> form, string field) =>
        form.SetItem(PlanForms.ChangeField, field[1..]);
}
