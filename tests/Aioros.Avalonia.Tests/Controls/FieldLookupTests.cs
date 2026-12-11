using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Forms;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Avalonia.Controls;

namespace Aioros.Avalonia.Tests.Controls;

public sealed partial class FieldLookupTests(EngineFixture fixture)
{
    private const string Body = """
        <StackPanel>
          <TextBox Name="name" IsVisible="{Binding ShowName}" Text="{Binding Name}" />
          <CheckBox Name="agreed" IsChecked="{Binding Agreed}" Content="Agreed" />
          <Button Name="save" Command="{Binding SaveCommand}" Content="Save" />
        </StackPanel>
        """;

    [Fact]
    [Trait("AC", "ENGINE-494")]
    public async Task APostWhoseNamesAllStandOnThePageIsBoundWithoutWritingThePageAsync()
    {
        var (name, _, save) = await NamesAsync(new LookupForm());
        var model = new LookupForm();
        var form = ImmutableDictionary<string, string>.Empty.Add(name, "Ada").Add("_btn", save);

        var found = await LookUpAsync(model, form);
        await fixture.PostAsync(Body, model, (name, "Ada"), ("_btn", save));

        Assert.Equal(["TextBox", "Button"], found);
        Assert.Equal(("Ada", 1), (model.Name, model.Saves));
    }

    [Fact]
    [Trait("AC", "ENGINE-495")]
    public async Task APostedNameTheShownPageDoesNotHoldIsLeftToThePagesWriteAsync()
    {
        var (name, _, _) = await NamesAsync(new LookupForm());
        var model = new LookupForm { ShowName = false, Name = "kept" };

        var found = await LookUpAsync(model, ImmutableDictionary<string, string>.Empty.Add(name, "Ada"));
        await fixture.PostAsync(Body, model, (name, "Ada"));

        Assert.Null(found);
        Assert.Equal("kept", model.Name);
    }

    [Fact]
    [Trait("AC", "ENGINE-496")]
    public async Task ACheckedBoxThePostLeavesOutIsLeftToThePagesWriteAsync()
    {
        var (name, _, _) = await NamesAsync(new LookupForm { Agreed = true });
        var model = new LookupForm { Agreed = true };

        var found = await LookUpAsync(model, ImmutableDictionary<string, string>.Empty.Add(name, "Ada"));
        await fixture.PostAsync(Body, model, (name, "Ada"));

        Assert.Null(found);
        Assert.Equal(("Ada", false), (model.Name, model.Agreed));
    }

    [Fact]
    [Trait("AC", "ENGINE-497")]
    public async Task ALookupCheckedAgainstThePagesWriteFailsOnAFieldTheWriteDoesNotNameAsync()
    {
        var model = new LookupForm { ShowName = false };

        var failure = await fixture.Host.InvokeAsync(() => With(model, (window, root) =>
        {
            var (_, written) = HtmlCompiler.CompileWithFields(window, root, [model], planning: false);
            var wrong = new FormFields();
            wrong.Add(root.FindControl<TextBox>("name")!);
            return Assert.Throws<InvalidOperationException>(() => FieldLookup.Verify(wrong, written, new PostedForm(ImmutableDictionary<string, string>.Empty, [])));
        }), TestContext.Current.CancellationToken);

        Assert.Contains("names TextBox#name, the write nothing", failure.Message, StringComparison.Ordinal);
    }

    private async Task<(string Name, string Agreed, string Save)> NamesAsync(LookupForm model)
    {
        var html = await fixture.HtmlAsync(Body, model);
        var fields = Field().Matches(html).Select(static match => match.Groups[1].Value).ToList();
        return (fields[0], fields[1], Button().Match(html).Groups[1].Value);
    }

    /// <summary>The types of the controls the lookup names, checked against the page's write, or nothing when it leaves the post to the write.</summary>
    private async Task<List<string>?> LookUpAsync(LookupForm model, ImmutableDictionary<string, string> form) =>
        await fixture.Host.InvokeAsync(() => With(model, (window, root) =>
        {
            var posted = new PostedForm(form, []);
            if (FieldLookup.Of(window, posted) is not { } found)
            {
                return null;
            }

            FieldLookup.Verify(found, HtmlCompiler.CompileWithFields(window, root, [model], planning: false).Fields, posted);
            return found.Select(static control => control.GetType().Name).ToList();
        }), TestContext.Current.CancellationToken);

    private T With<T>(LookupForm model, Func<Window, Control, T> body)
    {
        var (window, root) = PageWindows.Mount(() => PageComposer.Compose([() => fixture.Sources.Parse(ControlHarness.Xaml(Body, nameof(LookupForm)))], [model]), "light");
        try
        {
            PageWindows.Settle(window);
            Realization.Realize(window);
            return body(window, root);
        }
        finally
        {
            PageWindows.Unmount(window, root);
        }
    }

    [GeneratedRegex("<input[^>]*? name=\"(f[^\"]+)\"")]
    private static partial Regex Field();

    [GeneratedRegex("name=\"_btn\" value=\"([^\"]+)\"")]
    private static partial Regex Button();
}
