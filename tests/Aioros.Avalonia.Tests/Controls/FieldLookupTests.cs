using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Forms;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Pages;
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

    [Fact]
    [Trait("AC", "ENGINE-514")]
    public async Task ALookupCheckedAgainstThePagesWriteFailsOnAListTheWriteNumbersOtherwiseAsync()
    {
        var model = new PickTable();

        var failure = await fixture.Host.InvokeAsync(() => WithPage(Table(Cell), model, (window, root) =>
        {
            var (_, written) = HtmlCompiler.CompileWithFields(window, root, [model], planning: false);
            var wrong = new FormFields();
            wrong.EnterList();
            wrong.ListItem(null);
            wrong.Add(written[1]);
            wrong.Shape();
            return Assert.Throws<InvalidOperationException>(() => FieldLookup.Verify(wrong, written, new PostedForm(ImmutableDictionary<string, string>.Empty, [])));
        }), TestContext.Current.CancellationToken);

        Assert.Contains("is in a list, in the write not", failure.Message, StringComparison.Ordinal);
        Assert.Contains("the lists' mark is", failure.Message, StringComparison.Ordinal);
        Assert.Contains("is in the write's lists, not in the lookup's", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-515")]
    public async Task APostToATableIsBoundWithoutWritingThePageAsync()
    {
        var html = await fixture.HtmlAsync(Table(Cell, after: Grid + Names), new PickTable());
        var fields = Field().Matches(html).Select(static match => match.Groups[1].Value).ToList();
        var form = PostedForms.Of(html).SetItem(fields[2], "on").SetItem(PlanForms.ChangeField, fields[2][1..]);
        var model = new PickTable();

        var found = await LookUpPageAsync(Table(Cell, after: Grid + Names), new PickTable(), form);
        await fixture.Engine.PostXamlAsync(ControlHarness.Xaml(Table(Cell, after: Grid + Names), nameof(PickTable)), [model], form, [], "light", TestContext.Current.CancellationToken);

        Assert.Equal(["TextBox", "CheckBox", "CheckBox", "CheckBox", "CheckBox"], found);
        Assert.Equal([true, false, false], model.Rows.Select(static row => row.IsPicked));
    }

    [Fact]
    [Trait("AC", "ENGINE-516")]
    public async Task ATableTheLookupCannotNumberAsTheWriteDoesIsLeftToTheWriteAsync()
    {
        const string Before = """<ItemsControl ItemsSource="{Binding Rows}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="m:PickRow"><CheckBox IsChecked="{Binding IsPicked}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""";
        string[] bodies =
        [
            Table("""<StackPanel><CheckBox IsChecked="{Binding IsPicked}" /><Button Content="Drop" Command="{Binding DropCommand}" /></StackPanel>"""),
            Table("""<StackPanel><CheckBox IsChecked="{Binding IsPicked}" /><TextBox Text="{Binding Name, Mode=OneWay}" IsVisible="{Binding IsPicked}" /></StackPanel>"""),
            Table(Cell, Before),
            Table(Cell, after: """<DataGrid ItemsSource="{Binding Rows}"><DataGrid.Columns><DataGridCheckBoxColumn Header="Picked" Binding="{Binding IsPicked}" x:DataType="m:PickRow" /></DataGrid.Columns></DataGrid>"""),
        ];
        var shown = await fixture.HtmlAsync(Table(Cell), new PickTable());
        var grown = new PickTable();
        grown.Rows.Add(new PickRow("Barbara"));

        var stale = await LookUpPageAsync(Table(Cell), grown, PostedForms.Of(shown));
        var refused = new List<List<string>?>();
        foreach (var body in bodies)
        {
            refused.Add(await LookUpPageAsync(body, new PickTable(), PostedForms.Of(await fixture.HtmlAsync(body, new PickTable()))));
        }

        Assert.Null(stale);
        Assert.All(refused, Assert.Null);
    }


    [Fact]
    [Trait("AC", "ENGINE-517")]
    public async Task APostToATableABindingHidesIsLeftToTheWriteAsync()
    {
        var body = Table(Cell).Replace("<TableView ItemsSource", "<Border IsVisible=\"{Binding ShowRows}\"><TableView ItemsSource", StringComparison.Ordinal)
            .Replace("</TableView>", "</TableView></Border>", StringComparison.Ordinal);
        var shown = await fixture.HtmlAsync(body, new PickTable());
        var fields = Field().Matches(shown).Select(static match => match.Groups[1].Value).ToList();
        var form = PostedForms.Of(shown).SetItem(fields[2], "on").SetItem(fields[3], "on");
        var model = new PickTable { ShowRows = false };

        var found = await LookUpPageAsync(body, new PickTable { ShowRows = false }, form);
        await fixture.Engine.PostXamlAsync(ControlHarness.Xaml(body, nameof(PickTable)), [model], form, [], "light", TestContext.Current.CancellationToken);

        Assert.Null(found);
        Assert.Equal([false, false, false], model.Rows.Select(static row => row.IsPicked));
    }

    [Fact]
    [Trait("AC", "ENGINE-519")]
    public async Task APostFoundWithoutWritingThePageBindsAListsSelectionIntoEveryItemAsync()
    {
        const string Rights = """<ListBox SelectionMode="Multiple"><ListBoxItem IsSelected="True">Read</ListBoxItem><ListBoxItem>Write</ListBoxItem><ListBoxItem IsSelected="True">Share</ListBoxItem></ListBox>""";
        string[] bodies = [$$"""<StackPanel><TextBox Text="{Binding Note}" />{{Rights}}</StackPanel>""", Table(Cell, after: Rights)];
        var answers = new List<(bool Found, bool Read, bool Share)>();
        foreach (var body in bodies)
        {
            var html = await fixture.HtmlAsync(body, new PickTable());
            var rights = Field().Matches(html).Select(static match => match.Groups[1].Value).Last();
            var form = PostedForms.Of(html).SetItem(rights, "0").SetItem(PlanForms.ChangeField, rights[1..]);
            var found = await LookUpPageAsync(body, new PickTable(), form);
            var answer = await UnverifiedAsync(() => fixture.Engine.PostXamlAsync(ControlHarness.Xaml(body, nameof(PickTable)), [new PickTable()], form, [], "light", TestContext.Current.CancellationToken));
            var written = EngineFixture.Body(answer.Page!, new PickTable());
            answers.Add((found is not null, written.Contains($"name=\"{rights}\" value=\"0\" checked", StringComparison.Ordinal), written.Contains($"name=\"{rights}\" value=\"2\" checked", StringComparison.Ordinal)));
        }

        Assert.Equal([(true, true, false), (true, true, false)], answers);
    }

    /// <summary>Runs a post whose lookup is not checked against the page's write, as in production, where the write realizes the page first.</summary>
    private static async Task<T> UnverifiedAsync<T>(Func<ValueTask<T>> post)
    {
        FieldLookup.Verifying = false;
        try
        {
            return await post();
        }
        finally
        {
            FieldLookup.Verifying = true;
        }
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

    private const string Cell = """<CheckBox IsChecked="{Binding IsPicked}" />""";

    private const string Names = """<ListBox ItemsSource="{Binding Rows}"><ListBox.ItemTemplate><DataTemplate x:DataType="m:PickRow"><StackPanel><TextBlock Text="{Binding Name}" /></StackPanel></DataTemplate></ListBox.ItemTemplate></ListBox>""";

    private const string Grid = """<DataGrid ItemsSource="{Binding Rows}" IsReadOnly="True"><DataGrid.Columns><DataGridTextColumn Header="Name" Binding="{Binding Name}" x:DataType="m:PickRow" /><DataGridTemplateColumn Header="Shown"><DataGridTemplateColumn.CellTemplate><DataTemplate x:DataType="m:PickRow"><TextBlock Text="{Binding Name}" /></DataTemplate></DataGridTemplateColumn.CellTemplate></DataGridTemplateColumn></DataGrid.Columns></DataGrid>""";

    private static string Table(string cell, string before = "", string after = "") => $$"""
        <StackPanel>
          {{before}}
          <TextBox Text="{Binding Note}" />
          <TableView ItemsSource="{Binding Rows}">
            <TableView.Columns>
              <TableViewColumn Width="48">
                <TableViewColumn.Header><CheckBox IsChecked="{Binding AllPicked}" /></TableViewColumn.Header>
                <TableViewColumn.CellTemplate><DataTemplate x:DataType="m:PickRow">{{cell}}</DataTemplate></TableViewColumn.CellTemplate>
              </TableViewColumn>
              <TableViewColumn Header="Name" Binding="{Binding Name}" x:DataType="m:PickRow" />
            </TableView.Columns>
          </TableView>
          {{after}}
        </StackPanel>
        """;

    private async Task<List<string>?> LookUpPageAsync(string body, object model, ImmutableDictionary<string, string> form) =>
        await fixture.Host.InvokeAsync(() => WithPage(body, model, (window, root) =>
        {
            var posted = new PostedForm(form, []);
            if (FieldLookup.Of(window, posted) is not { } found)
            {
                return null;
            }

            FieldLookup.Verify(found, HtmlCompiler.CompileWithFields(window, root, [model], planning: false).Fields, posted);
            return found.Select(static control => control.GetType().Name).ToList();
        }), TestContext.Current.CancellationToken);

    private T WithPage<T>(string body, object model, Func<Window, Control, T> run)
    {
        var (window, root) = PageWindows.Mount(() => PageComposer.Compose([() => fixture.Sources.Parse(ControlHarness.Xaml(body, model.GetType().Name))], [model]), "light");
        try
        {
            PageWindows.Settle(window);
            Realization.Realize(window);
            return run(window, root);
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
