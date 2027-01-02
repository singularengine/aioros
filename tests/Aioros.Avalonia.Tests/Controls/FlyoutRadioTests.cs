using System.Collections.Immutable;
using System.Text.RegularExpressions;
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

    [Theory]
    [Trait("AC", "ENGINE-972")]
    [InlineData("ItemsControl", "f1")]
    [InlineData("ListBox", "f2")]
    public async Task APostFromAFlyoutInAListsItemIsLeftToTheEngineAsync(string list, string dose)
    {
        var body = $$"""
            <StackPanel x:Name="Root">
              <CheckBox Content="Red" IsChecked="{Binding Red}" />
              <{{list}} ItemsSource="{Binding Rows}">
                <{{list}}.ItemTemplate>
                  <DataTemplate x:DataType="m:Pot">
                    <Button Content="Log">
                      <Button.Flyout>
                        <Flyout>
                          <StackPanel>
                            <NumericUpDown Value="{Binding Dose}" Minimum="50" Maximum="1000" Increment="50" FormatString="0 ml" />
                            <Button Content="Water" Command="{Binding #Root.((m:ChoiceRows)DataContext).WaterCommand}" CommandParameter="{Binding}" />
                          </StackPanel>
                        </Flyout>
                      </Button.Flyout>
                    </Button>
                  </DataTemplate>
                </{{list}}.ItemTemplate>
              </{{list}}>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(body, new ChoiceRows());
        var shown = EngineFixture.Body(page, new ChoiceRows());
        var typed = Changed(Names.Form(shown, ("f0", "on"), (dose, "300 ml")), Names.Form(shown, (dose, "300 ml")).Keys.Single());
        var watered = Names.Form(shown, (dose, "250 ml")).Add(PlanForms.ButtonField, Regex.Match(shown, "name=\"_btn\" value=\"([^\"]+)\"[^>]*>(?:(?!</button>).)*Water<").Groups[1].Value);
        var cleared = Changed(Names.Form(shown, (dose, "250 ml")), Names.Form(shown, ("f0", "on")).Keys.Single());
        var engined = new ChoiceRows();
        var engine = await fixture.Engine.PostXamlAsync(ControlHarness.Xaml(body, nameof(ChoiceRows)), [engined], typed, [], "light", TestContext.Current.CancellationToken, planAnswers: true);
        string? changed;
        string? pressed;
        string? kept;
        PostStatus? status;
        bool rendered;
        using (LocalValues.Use())
        {
            rendered = PlanForms.BindLocals(page.Plan, [new ChoiceRows()], watered, new AdapterSlotResolver());
        }

        using (LocalValues.Use())
        {
            changed = PlanForms.Refusal(page.Plan, [new ChoiceRows()], typed, new AdapterSlotResolver());
            pressed = PlanForms.Refusal(page.Plan, [new ChoiceRows()], watered, new AdapterSlotResolver());
            status = await PlanForms.ApplyAsync(page.Plan, [new ChoiceRows()], watered, new AdapterSlotResolver());
            kept = PlanForms.Refusal(page.Plan, [new ChoiceRows()], cleared, new AdapterSlotResolver());
        }

        Assert.StartsWith("it changes a field inside a flyout, which its answer writes open: f", changed, StringComparison.Ordinal);
        Assert.StartsWith("it presses a button inside a flyout, which its answer writes open: ", pressed, StringComparison.Ordinal);
        Assert.Null(status);
        Assert.False(rendered);
        Assert.Contains(" data-aioros-open", EngineFixture.Body(engine.Page!, engined), StringComparison.Ordinal);
        Assert.Null(kept);
    }

    private static ImmutableDictionary<string, string> Changed(ImmutableDictionary<string, string> form, string field) =>
        form.SetItem(PlanForms.ChangeField, field[1..]);
}
