using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed partial class FieldIdentityTests(EngineFixture fixture)
{
    private const string Body = """
        <StackPanel>
          <CheckBox Name="show" IsChecked="{Binding ShowExtra}" Content="Extra" />
          <TextBox IsVisible="{Binding ShowExtra}" Text="{Binding Extra}" />
          <CheckBox Name="danger" IsChecked="{Binding Danger}" Content="Danger" />
        </StackPanel>
        """;

    [Fact]
    [Trait("AC", "ENGINE-465")]
    public async Task AFieldKeepsItsNameWhenAControlBeforeItIsHiddenOrShownAsync()
    {
        var hidden = Names(await fixture.HtmlAsync(Body, new Disclosure()));
        var shown = Names(await fixture.HtmlAsync(Body, new Disclosure { ShowExtra = true }));

        Assert.Equal(hidden[^1], shown[^1]);
        Assert.Equal(hidden.Count, hidden.Distinct().Count());
        Assert.Equal(shown.Count, shown.Distinct().Count());
    }

    [Fact]
    [Trait("AC", "ENGINE-466")]
    public async Task APostFromAShapeTheServerNoLongerWritesNeverBindsIntoAnotherControlAsync()
    {
        var shown = Names(await fixture.HtmlAsync(Body, new Disclosure { ShowExtra = true }));
        var model = new Disclosure();

        await fixture.PostAsync(Body, model, (shown[0], "true"), (shown[1], "hello"));

        Assert.Equal((true, false), (model.ShowExtra, model.Danger));
        Assert.True(model.Extra is "hello" or "", model.Extra);
    }

    private static List<string> Names(string html) => [.. Name().Matches(html).Select(static match => match.Groups[1].Value)];

    [GeneratedRegex("<input[^>]*? name=\"(f[^\"]+)\"")]
    private static partial Regex Name();
}
