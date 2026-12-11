using System.Collections.Immutable;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Hosting.Incremental;
using Aioros.Avalonia.Tests.Models;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class IncrementalRenderTests(EngineFixture fixture)
{
    private const string Head = "<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"\n             xmlns:t=\"using:Aioros.Avalonia.Tests.Hosting\" x:DataType=\"t:Titled\">\n";

    private static string Page(string body) => Head + body + "</UserControl>";

    private const string Shown = """
          <StackPanel>
            <TextBlock Text="{Binding Title}" />
            <Border Padding="4">
              <TextBlock Text="before" />
            </Border>
            <StackPanel>
              <TextBlock Text="one" />
              <TextBlock Text="two" />
            </StackPanel>
            <TextBlock Text="tail" />
          </StackPanel>

        """;

    [Fact]
    [Trait("AC", "ENGINE-451")]
    public async Task AnEditInsideAPageSwapsOnlyTheElementItChangedAsync()
    {
        var (render, root) = await EditAsync("IncInner", Page(Shown), Page(Shown.Replace("<TextBlock Text=\"before\" />", "<TextBlock Text=\"after\" FontWeight=\"Bold\" />", StringComparison.Ordinal)));

        Assert.Equal((DesignRendering.Swapped, "6,8"), (render.Rendering, render.Swapped));
        Assert.Same(root.Tail, await TailAsync(render.Render));
        await SameAsFullAsync("IncInner", render.Answer, new Titled("Ada"));
    }

    [Fact]
    [Trait("AC", "ENGINE-452")]
    public async Task EditsInTwoPlacesSwapTheClosestElementHoldingBothAsync()
    {
        var edited = Shown.Replace("\"one\"", "\"uno\"", StringComparison.Ordinal).Replace("\"two\"", "\"dos\"", StringComparison.Ordinal);
        var (render, root) = await EditAsync("IncTwice", Page(Shown), Page(edited));

        Assert.Equal((DesignRendering.Swapped, "8,6"), (render.Rendering, render.Swapped));
        Assert.Same(root.Tail, await TailAsync(render.Render));
        await SameAsFullAsync("IncTwice", render.Answer, new Titled("Ada"));
    }

    [Fact]
    [Trait("AC", "ENGINE-453")]
    public async Task AnElementWhoseTypeOrChildrenChangedIsSwappedWholeAsync()
    {
        var typed = Shown.Replace("<TextBlock Text=\"before\" />", "<Button Content=\"before\" />", StringComparison.Ordinal);
        var (retyped, _) = await EditAsync("IncRetyped", Page(Shown), Page(typed));
        Assert.Equal((DesignRendering.Swapped, "6,8"), (retyped.Rendering, retyped.Swapped));
        await SameAsFullAsync("IncRetyped", retyped.Answer, new Titled("Ada"));

        var added = Shown.Replace("<TextBlock Text=\"two\" />", "<TextBlock Text=\"two\" />\n          <TextBlock Text=\"three\" />", StringComparison.Ordinal);
        var (grown, _) = await EditAsync("IncGrown", Page(Shown), Page(added), design: true);
        Assert.Equal((DesignRendering.Swapped, "8,6"), (grown.Rendering, grown.Swapped));
        await SameAsFullAsync(EngineFixture.Page("IncGrown"), grown.Answer, true, new Titled("Ada"));

        var removed = Shown.Replace("    <TextBlock Text=\"two\" />\n", string.Empty, StringComparison.Ordinal);
        var (shrunk, _) = await EditAsync("IncShrunk", Page(Shown), Page(removed), design: true);
        Assert.Equal((DesignRendering.Swapped, "8,6"), (shrunk.Rendering, shrunk.Swapped));
        await SameAsFullAsync(EngineFixture.Page("IncShrunk"), shrunk.Answer, true, new Titled("Ada"));
    }

    [Fact]
    [Trait("AC", "ENGINE-454")]
    public async Task AnEditInsideATemplateSwapsTheControlThatOwnsTheTemplateAsync()
    {
        const string Listed = """
              <StackPanel>
                <ItemsControl ItemsSource="{Binding Items}">
                  <ItemsControl.ItemTemplate>
                    <DataTemplate x:DataType="x:String">
                      <TextBlock Text="{Binding}" />
                    </DataTemplate>
                  </ItemsControl.ItemTemplate>
                </ItemsControl>
                <TextBlock Text="tail" />
              </StackPanel>

            """;
        var edited = Listed.Replace("<TextBlock Text=\"{Binding}\" />", "<TextBlock Text=\"{Binding}\" FontStyle=\"Italic\" />", StringComparison.Ordinal);
        var (render, root) = await EditAsync("IncTemplated", Page(Listed), Page(edited));

        Assert.Equal((DesignRendering.Swapped, "4,6"), (render.Rendering, render.Swapped));
        Assert.Same(root.Tail, await TailAsync(render.Render));
        await SameAsFullAsync("IncTemplated", render.Answer, new Titled("Ada"));
    }

    [Fact]
    [Trait("AC", "ENGINE-455")]
    public async Task AnEditThatCannotBeIsolatedRendersTheWholePageAsync()
    {
        (string Name, string Before, string After)[] cases =
        [
            ("IncRooted", Shown, Shown),
            ("IncResourced", "  <UserControl.Resources><x:String x:Key=\"word\">a</x:String></UserControl.Resources>\n" + Shown, "  <UserControl.Resources><x:String x:Key=\"word\">b</x:String></UserControl.Resources>\n" + Shown),
            ("IncNamed", Shown.Replace("<TextBlock Text=\"before\" />", "<TextBlock x:Name=\"word\" Text=\"before\" />", StringComparison.Ordinal), Shown.Replace("<TextBlock Text=\"before\" />", "<TextBlock x:Name=\"word\" Text=\"after\" />", StringComparison.Ordinal)),
            ("IncReading", Shown.Replace("<TextBlock Text=\"tail\" />", "<TextBlock x:Name=\"tail\" Text=\"tail\" />", StringComparison.Ordinal), Shown.Replace("<TextBlock Text=\"tail\" />", "<TextBlock x:Name=\"tail\" Text=\"tail\" />", StringComparison.Ordinal).Replace("<TextBlock Text=\"before\" />", "<TextBlock Text=\"{Binding #tail.Text}\" />", StringComparison.Ordinal)),
        ];

        foreach (var (name, before, after) in cases)
        {
            var rooted = name == "IncRooted";
            var (render, _) = await EditAsync(name, Page(before), rooted ? Page(after).Replace("x:DataType=", "Padding=\"2\" x:DataType=", StringComparison.Ordinal) : Page(after));

            Assert.Equal((DesignRendering.Whole, (string?)null), (render.Rendering, render.Swapped));
            await SameAsFullAsync(name, render.Answer, new Titled("Ada"));
        }
    }

    [Fact]
    [Trait("AC", "ENGINE-456")]
    public async Task AnEditOfALayoutOrOfTheLooksRendersTheWholePageAsync()
    {
        const string Layout = "Pages/IncrementalShell/Layout.axaml";
        var engine = new AvaloniaPageEngine(fixture.Host, fixture.Sources);
        var page = Laid("IncLaid", Layout);
        await ReloadAsync(engine, Layout, Shell("shell"));
        await ReloadAsync(engine, page.Source, Page(Shown));
        await AnswerAsync(engine, page, null, new Titled("Ada"));

        await ReloadAsync(engine, Layout, Shell("edited shell"));
        var laid = await AnswerAsync(engine, page, null, new Titled("Ada"));
        Assert.Equal(DesignRendering.Whole, engine.LastDesign?.Rendering);
        await SameAsFullAsync(page, laid, null, new Titled("Ada"));

        await ReloadAsync(engine, "Pages/IncrementalLooks/Styles.axaml", "<Styles xmlns=\"https://github.com/avaloniaui\"><Style Selector=\"TextBlock\" /></Styles>");
        await AnswerAsync(engine, page, null, new Titled("Ada"));
        Assert.Equal(DesignRendering.Whole, engine.LastDesign?.Rendering);
    }

    [Fact]
    [Trait("AC", "ENGINE-457")]
    public async Task AKeptPageShowsTheNewRequestsModelsAsync()
    {
        var engine = new AvaloniaPageEngine(fixture.Host, fixture.Sources);
        var page = EngineFixture.Page("IncRemodeled");
        await ReloadAsync(engine, page.Source, Page(Shown));
        await AnswerAsync(engine, page, new Titled("Ada"));

        var kept = await AnswerAsync(engine, page, new Titled("Grace"));
        Assert.Equal(DesignRendering.Kept, engine.LastDesign?.Rendering);
        Assert.Contains("Grace", EngineFixture.Body(kept, new Titled("Grace")), StringComparison.Ordinal);
        await SameAsFullAsync(page, kept, new Titled("Grace"));

        await ReloadAsync(engine, page.Source, Page(Shown.Replace("\"tail\"", "\"end\"", StringComparison.Ordinal)));
        var swapped = await AnswerAsync(engine, page, new Titled("Linus"));
        Assert.Equal(DesignRendering.Swapped, engine.LastDesign?.Rendering);
        await SameAsFullAsync(page, swapped, new Titled("Linus"));
    }

    [Fact]
    [Trait("AC", "ENGINE-458")]
    public async Task TheShellIsNotLaidOutAgainWhenOnlyThePageChangedAsync()
    {
        const string Layout = "Pages/IncrementalModal/Layout.axaml";
        const string Shell = ModalShell;
        var engine = new AvaloniaPageEngine(fixture.Host, fixture.Sources);
        var page = Laid("IncModaled", Layout);
        await ReloadAsync(engine, Layout, Shell);
        await ReloadAsync(engine, page.Source, Page(Shown));
        await AnswerAsync(engine, page, null, new Titled("Ada"));
        var before = await MeasuresAsync(engine);

        await ReloadAsync(engine, page.Source, Page(Shown.Replace("\"before\"", "\"after\"", StringComparison.Ordinal)));
        var answer = await AnswerAsync(engine, page, null, new Titled("Ada"));

        Assert.Equal((DesignRendering.Swapped, 1), (engine.LastDesign?.Rendering, engine.LastDesign?.Written));
        Assert.Equal(before, await MeasuresAsync(engine));
        await SameAsFullAsync(page, answer, null, new Titled("Ada"));
    }

    [Fact]
    [Trait("AC", "ENGINE-459")]
    public async Task APageWhoseEarlierTextIsUnknownIsRenderedWholeOnItsFirstEditAsync()
    {
        var sources = new XamlSources(typeof(TestApp).Assembly, EngineFixture.ProjectDirectory);
        var engine = new AvaloniaPageEngine(fixture.Host, sources);
        var page = EngineFixture.Page("Simple");
        await AnswerAsync(engine, page);

        await ReloadAsync(engine, page.Source, Page(Shown));
        var first = await AnswerAsync(engine, page, new Titled("Ada"));
        Assert.Equal(DesignRendering.Whole, engine.LastDesign?.Rendering);
        await SameAsFullAsync(sources, page, first, new Titled("Ada"));

        await ReloadAsync(engine, page.Source, Page(Shown.Replace("\"tail\"", "\"end\"", StringComparison.Ordinal)));
        var next = await AnswerAsync(engine, page, new Titled("Ada"));
        Assert.Equal(DesignRendering.Swapped, engine.LastDesign?.Rendering);
        await SameAsFullAsync(sources, page, next, new Titled("Ada"));
    }

    [Fact]
    [Trait("AC", "ENGINE-460")]
    public async Task AKeptPageWritesTheEntrancesOfItsFirstRenderAsync()
    {
        var entering = Shown.Replace("    <TextBlock Text=\"tail\" />", "    <m:Entering Width=\"40\" Height=\"20\" Background=\"Red\" />\n    <TextBlock Text=\"tail\" />", StringComparison.Ordinal);
        static string Entering(string body) => Page(body).Replace("x:DataType=", "xmlns:m=\"using:Aioros.Avalonia.Tests.Models\" x:DataType=", StringComparison.Ordinal);
        var engine = new AvaloniaPageEngine(fixture.Host, fixture.Sources);
        var page = EngineFixture.Page("IncEntering");
        await ReloadAsync(engine, page.Source, Entering(entering));
        await AnswerAsync(new AvaloniaPageEngine(fixture.Host, fixture.Sources), page, new Titled("Ada"));
        var first = await AnswerAsync(engine, page, new Titled("Ada"));
        Assert.Contains("@starting-style", first.Css, StringComparison.Ordinal);

        var kept = await AnswerAsync(engine, page, new Titled("Ada"));
        Assert.Equal(DesignRendering.Kept, engine.LastDesign?.Rendering);
        await SameAsFullAsync(page, kept, new Titled("Ada"));

        await ReloadAsync(engine, page.Source, Entering(entering.Replace("\"before\"", "\"after\"", StringComparison.Ordinal)));
        var swapped = await AnswerAsync(engine, page, new Titled("Ada"));
        Assert.Equal(DesignRendering.Swapped, engine.LastDesign?.Rendering);
        await SameAsFullAsync(page, swapped, new Titled("Ada"));
    }

    [Fact]
    [Trait("AC", "ENGINE-461")]
    public async Task AnEditInsideAPageWritesOnlyTheElementItSwappedAsync()
    {
        var engine = new AvaloniaPageEngine(fixture.Host, fixture.Sources);
        var page = EngineFixture.Page("IncWritten");
        await ReloadAsync(engine, page.Source, Page(Shown));
        await AnswerAsync(engine, page, new Titled("Ada"));
        var whole = engine.LastDesign!.Written;

        await ReloadAsync(engine, page.Source, Page(Shown.Replace("<TextBlock Text=\"before\" />", "<TextBlock Text=\"after\" FontWeight=\"Bold\" />", StringComparison.Ordinal)));
        var swapped = await AnswerAsync(engine, page, new Titled("Ada"));
        Assert.Equal((DesignRendering.Swapped, 1), (engine.LastDesign?.Rendering, engine.LastDesign?.Written));
        Assert.True(whole > 5, $"{whole} controls in the whole page");
        await SameAsFullAsync(page, swapped, new Titled("Ada"));

        var kept = await AnswerAsync(engine, page, new Titled("Ada"));
        Assert.Equal((DesignRendering.Kept, 0), (engine.LastDesign?.Rendering, engine.LastDesign?.Written));
        await SameAsFullAsync(page, kept, new Titled("Ada"));
    }

    [Fact]
    [Trait("AC", "ENGINE-462")]
    public async Task ASwapThatChangesTheRestOfThePageWritesTheWholePageAsync()
    {
        const string Sized = "<TextBlock Width=\"60\" TextWrapping=\"Wrap\" Text=\"short\" />";
        const string Layout = "Pages/IncrementalShown/Layout.axaml";
        (string Name, string Before, string After, string Model, bool Shown)[] cases =
        [
            ("IncRemodel", Shown, Shown.Replace("\"before\"", "\"after\"", StringComparison.Ordinal), "Grace", false),
            ("IncResized", Shown.Replace("<TextBlock Text=\"before\" />", Sized, StringComparison.Ordinal), Shown.Replace("<TextBlock Text=\"before\" />", Sized.Replace("short", "a much longer text that wraps", StringComparison.Ordinal), StringComparison.Ordinal), "Ada", true),
            ("IncField", Shown.Replace("<TextBlock Text=\"before\" />", "<TextBox Text=\"a\" />", StringComparison.Ordinal), Shown.Replace("<TextBlock Text=\"before\" />", "<TextBox Text=\"b\" />", StringComparison.Ordinal), "Ada", false),
        ];

        foreach (var (name, before, after, model, shown) in cases)
        {
            var engine = new AvaloniaPageEngine(fixture.Host, fixture.Sources);
            var page = shown ? Laid(name, Layout) : EngineFixture.Page(name);
            object?[] models = shown ? [null, new Titled(model)] : [new Titled(model)];
            await ReloadAsync(engine, Layout, ModalShell);
            await ReloadAsync(engine, page.Source, Page(before));
            await AnswerAsync(engine, page, shown ? [null, new Titled("Ada")] : [new Titled("Ada")]);
            var whole = engine.LastDesign!.Written;

            await ReloadAsync(engine, page.Source, Page(after));
            var answer = await AnswerAsync(engine, page, models);

            Assert.Equal((name, DesignRendering.Swapped, whole), (name, engine.LastDesign?.Rendering, engine.LastDesign?.Written));
            await SameAsFullAsync(page, answer, models);
        }
    }

    private const string ModalShell = """
        <UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                     xmlns:a="https://aioros.dev" xmlns:m="using:Aioros.Avalonia.Tests.Models" xmlns:t="using:Aioros.Avalonia.Tests.Hosting">
          <StackPanel>
            <m:PromptHost Height="200" />
            <t:CountsMeasures />
            <m:MarkedModal />
            <a:Outlet />
          </StackPanel>
        </UserControl>
        """;

    [Fact]
    [Trait("AC", "ENGINE-463")]
    public async Task KeptPagesAreBoundedTheOneAnsweredLongestAgoLeavingFirstAsync()
    {
        var engine = new AvaloniaPageEngine(fixture.Host, fixture.Sources, keptPages: 2);
        List<PageDefinition> pages = [EngineFixture.Page("IncFirst"), EngineFixture.Page("IncSecond"), EngineFixture.Page("IncThird")];
        foreach (var page in pages)
        {
            await ReloadAsync(engine, page.Source, Page(Shown));
        }

        await AnswerAsync(engine, pages[0], new Titled("Ada"));
        var first = await fixture.Host.InvokeAsync(() => (Window)TopLevel.GetTopLevel(engine.LastDesign!.Root)!, TestContext.Current.CancellationToken);
        var closed = false;
        await fixture.Host.InvokeAsync(() => { first.Closed += (_, _) => closed = true; return true; }, TestContext.Current.CancellationToken);
        await AnswerAsync(engine, pages[1], new Titled("Ada"));
        await AnswerAsync(engine, pages[2], new Titled("Ada"));

        var kept = await fixture.Host.InvokeAsync(() => engine.KeptWindows, TestContext.Current.CancellationToken);
        Assert.True(closed);
        Assert.Equal(2, kept.Length);
        Assert.DoesNotContain(first, kept);

        var again = await AnswerAsync(engine, pages[0], new Titled("Ada"));
        Assert.Equal(DesignRendering.Whole, engine.LastDesign?.Rendering);
        await SameAsFullAsync(pages[0], again, new Titled("Ada"));
    }

    private const string Lists = """
          <StackPanel>
            <TextBlock Text="{Binding Title}" />
            <Border Padding="4">
              <TextBlock Text="before" />
            </Border>
            <ItemsControl ItemsSource="{Binding Entries}">
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="t:Entry">
                  <TextBlock Text="{Binding Name}" />
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            <Border Padding="2">
              <ItemsControl ItemsSource="{Binding Items}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="x:String">
                    <TextBlock Text="{Binding}" />
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </Border>
          </StackPanel>

        """;

    [Fact]
    [Trait("AC", "ENGINE-464")]
    public async Task ANewListEqualToTheLastOneIsNotAChangeAsync()
    {
        var engine = new AvaloniaPageEngine(fixture.Host, fixture.Sources);
        var page = EngineFixture.Page("IncLists");
        await ReloadAsync(engine, page.Source, Page(Lists));
        await AnswerAsync(engine, page, new Titled("Ada"));
        var whole = engine.LastDesign!.Written;

        var equal = new Titled("Ada");
        await ReloadAsync(engine, page.Source, Page(Lists.Replace("\"before\"", "\"after\"", StringComparison.Ordinal)));
        var same = await AnswerAsync(engine, page, equal);
        Assert.Equal((DesignRendering.Swapped, 1), (engine.LastDesign?.Rendering, engine.LastDesign?.Written));
        await SameAsFullAsync(page, same, equal);

        var entries = new Titled("Ada") { Entries = [new Entry("Ada"), new Entry("Linus")] };
        await ReloadAsync(engine, page.Source, Page(Lists.Replace("\"before\"", "\"again\"", StringComparison.Ordinal)));
        var changed = await AnswerAsync(engine, page, entries);
        Assert.Equal((DesignRendering.Swapped, whole), (engine.LastDesign?.Rendering, engine.LastDesign?.Written));
        await SameAsFullAsync(page, changed, entries);

        var items = new Titled("Ada") { Entries = entries.Entries, Items = ["first", "third"] };
        await ReloadAsync(engine, page.Source, Page(Lists.Replace("\"before\"", "\"again\"", StringComparison.Ordinal).Replace("Padding=\"2\"", "Padding=\"3\"", StringComparison.Ordinal)));
        var own = await AnswerAsync(engine, page, items);
        Assert.Equal(DesignRendering.Swapped, engine.LastDesign?.Rendering);
        Assert.InRange(engine.LastDesign!.Written, 2, whole - 1);
        await SameAsFullAsync(page, own, items);
    }

    private static PageDefinition Laid(string name, string layout) =>
        new($"/{name}", $"Pages/{name}/Page.axaml", _ => null, [new LayoutDefinition(layout, _ => null)]);

    private static string Shell(string text) =>
        $"<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:a=\"https://aioros.dev\">\n  <StackPanel>\n    <TextBlock Text=\"{text}\" />\n    <a:Outlet />\n  </StackPanel>\n</UserControl>";

    private sealed record Edited(DesignRendering Rendering, string? Swapped, DesignRender Render, CompiledPage Answer);

    private sealed record Before(Control Tail);

    private async Task<(Edited Render, Before Root)> EditAsync(string name, string before, string after, bool design = false)
    {
        var engine = new AvaloniaPageEngine(fixture.Host, fixture.Sources);
        var page = EngineFixture.Page(name);
        await ReloadAsync(engine, page.Source, before);
        await AnswerAsync(engine, page, design, new Titled("Ada"));
        var tail = await TailAsync(engine.LastDesign!);

        await ReloadAsync(engine, page.Source, after);
        var answer = await AnswerAsync(engine, page, design, new Titled("Ada"));
        var render = engine.LastDesign!;
        return (new Edited(render.Rendering, render.Swapped, render, answer), new Before(tail));
    }

    private async Task<Control> TailAsync(DesignRender render) =>
        await fixture.Host.InvokeAsync(() => render.Root.GetSelfAndLogicalDescendants().OfType<TextBlock>().Last(), TestContext.Current.CancellationToken);

    private async Task<int> MeasuresAsync(AvaloniaPageEngine engine) =>
        await fixture.Host.InvokeAsync(() => TopLevel.GetTopLevel(engine.LastDesign!.Root) is Visual window ? window.GetVisualDescendants().OfType<CountsMeasures>().Single().Measures : -1, TestContext.Current.CancellationToken);

    private static async Task ReloadAsync(AvaloniaPageEngine engine, string source, string xaml) =>
        Assert.Null(await engine.ReloadAsync(source, xaml, TestContext.Current.CancellationToken));

    private static ValueTask<CompiledPage> AnswerAsync(AvaloniaPageEngine engine, PageDefinition page, params object?[] models) =>
        AnswerAsync(engine, page, false, models);

    private static ValueTask<CompiledPage> AnswerAsync(AvaloniaPageEngine engine, PageDefinition page, bool design, params object?[] models) =>
        design
            ? engine.DesignAsync(page, [.. models], "light", TestContext.Current.CancellationToken)
            : engine.AnswerAsync(page, [.. models], "light", TestContext.Current.CancellationToken);

    private Task SameAsFullAsync(string name, CompiledPage answer, params object?[] models) =>
        SameAsFullAsync(EngineFixture.Page(name), answer, models);

    private Task SameAsFullAsync(PageDefinition page, CompiledPage answer, params object?[] models) =>
        SameAsFullAsync(fixture.Sources, page, answer, false, models);

    private Task SameAsFullAsync(PageDefinition page, CompiledPage answer, bool design, params object?[] models) =>
        SameAsFullAsync(fixture.Sources, page, answer, design, models);

    private Task SameAsFullAsync(XamlSources sources, PageDefinition page, CompiledPage answer, params object?[] models) =>
        SameAsFullAsync(sources, page, answer, false, models);

    private async Task SameAsFullAsync(XamlSources sources, PageDefinition page, CompiledPage answer, bool design, params object?[] models)
    {
        var full = await AnswerAsync(new AvaloniaPageEngine(fixture.Host, sources), page, design, models);

        Assert.Equal(EngineFixture.Body(full, models), EngineFixture.Body(answer, models));
        Assert.Equal((full.Css, full.Background, full.Foreground), (answer.Css, answer.Background, answer.Foreground));
    }
}

public sealed record Titled(string Title)
{
    public ImmutableArray<string> Items { get; init; } = ["first", "second"];

    public ImmutableArray<Entry> Entries { get; init; } = [new Entry("Ada"), new Entry("Grace")];
}

public sealed record Entry(string Name);

/// <summary>A control that counts how often it is measured, so a test sees whether a render laid it out again.</summary>
public sealed class CountsMeasures : Control
{
    public int Measures { get; private set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        Measures++;
        return new Size(10, 10);
    }
}
