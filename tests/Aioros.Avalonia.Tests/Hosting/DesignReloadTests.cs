using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Targets.Ssr.Pages;
using Avalonia.Controls;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class DesignReloadTests(EngineFixture fixture)
{
    private const string Head = "<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"\n             xmlns:m=\"using:Aioros.Avalonia.Tests.Models\">\n";

    private static string Page(string body) => Head + "  <StackPanel>\n" + body + "  </StackPanel>\n</UserControl>";

    [Fact]
    [Trait("AC", "ENGINE-447")]
    public async Task AReloadThatDoesNotLoadNamesItsLineAndColumnAsync()
    {
        const string Source = "Pages/Positioned/Page.axaml";
        (string Xaml, int Line, int Column)[] cases =
        [
            ("<UserControl", 1, 13),
            (string.Empty, 1, 1),
            (Page("    <TextBlock Text=\"a\">\n"), 5, 5),
            (Page("    <Nope />\n"), 4, 6),
            (Page("    <TextBlock Nope=\"1\" />\n"), 4, 6),
            (Page("    <TextBlock Width=\"abc\" />\n"), 4, 16),
            (Page("    <TextBlock x:Name=\"a\" />\n    <Border>\n      <TextBlock Name=\"a\" />\n    </Border>\n"), 6, 8),
        ];

        Assert.Null(await fixture.Engine.ReloadAsync(Source, Page("    <TextBlock Text=\"kept\" />\n"), TestContext.Current.CancellationToken));
        foreach (var (xaml, line, column) in cases)
        {
            var failure = await fixture.Engine.ReloadAsync(Source, xaml, TestContext.Current.CancellationToken);

            Assert.NotNull(failure);
            Assert.False(string.IsNullOrEmpty(failure.Message));
            Assert.Equal((line, column), (failure.Line, failure.Column));
        }

        var page = await fixture.RenderAsync(EngineFixture.Page("Positioned"), "light");
        Assert.Contains("kept", EngineFixture.Body(page), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-507")]
    public async Task ReloadedXamlDoesNotKeepEveryCompiledTypeAliveAsync()
    {
        const string Source = "Pages/Recycled/Page.axaml";
        const int Pushes = 96;
        for (var push = 0; push < Pushes; push++)
        {
            Assert.Null(await fixture.Engine.ReloadAsync(Source, Page($"    <TextBlock Text=\"push {push}\" />\n"), TestContext.Current.CancellationToken));
        }

        var page = await fixture.RenderAsync(EngineFixture.Page("Recycled"), "light");
        var retained = RetainedBuilders("Recycled");

        Assert.Contains("push 95", EngineFixture.Body(page), StringComparison.Ordinal);
        Assert.InRange(retained, 1, 32);
    }

    [Fact]
    [Trait("AC", "ENGINE-522")]
    public async Task ATemplateBuiltBeforeTheLoaderIsReplacedStillBuildsAsync()
    {
        const string Source = "Pages/Templated/Page.axaml";
        var cancellationToken = TestContext.Current.CancellationToken;
        var (held, module) = await fixture.Engine.DispatchAsync(() => (fixture.Sources.Parse(Page("    <ItemsControl>\n      <ItemsControl.ItemTemplate>\n        <DataTemplate>\n          <TextBlock Text=\"templated\" />\n        </DataTemplate>\n      </ItemsControl.ItemTemplate>\n    </ItemsControl>\n"), Source), new WeakReference<System.Reflection.Assembly>(RuntimeCompiler.Module!)), cancellationToken);
        for (var compile = 0; compile < RuntimeCompiler.Limit; compile++)
        {
            await fixture.Engine.DispatchAsync(() => fixture.Sources.Parse(Page($"    <TextBlock Text=\"compile {compile}\" />\n"), Source), cancellationToken);
        }

        Collect();
        Assert.True(module.TryGetTarget(out _));
        var built = await fixture.Engine.DispatchAsync(() => held is UserControl { Content: StackPanel { Children: [ItemsControl { ItemTemplate: { } template }, ..] } } && template.Build("item") is TextBlock text ? text.Text : null, cancellationToken);

        Assert.Equal("templated", built);
        GC.KeepAlive(held);
    }

    private static int RetainedBuilders(string page)
    {
        Collect();
        return AppDomain.CurrentDomain.GetAssemblies()
            .Where(static assembly => assembly.IsDynamic)
            .SelectMany(Types)
            .Count(type => type.Name.StartsWith("Builder_", StringComparison.Ordinal) && type.Name.Contains("Pages_" + page + "_", StringComparison.Ordinal));
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "S1215", Justification = "Whether a compiled module is freed or kept is what the criteria check, so the tests collect.")]
    private static void Collect()
    {
        for (var collection = 0; collection < 8; collection++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }

    private static IEnumerable<Type> Types(System.Reflection.Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (System.Reflection.ReflectionTypeLoadException partial)
        {
            return partial.Types.OfType<Type>();
        }
    }

    [Fact]
    [Trait("AC", "ENGINE-448")]
    public async Task AReloadThatFailsWhenLaidOutKeepsTheLastValidXamlAsync()
    {
        const string Source = "Pages/LaidOut/Page.axaml";
        Assert.Null(await fixture.Engine.ReloadAsync(Source, Page("    <TextBlock Text=\"valid\" />\n"), TestContext.Current.CancellationToken));

        var throwing = await fixture.Engine.ReloadAsync(Source, Page("    <TextBlock Text=\"replaced\" />\n    <m:MeasureFails />\n"), TestContext.Current.CancellationToken);
        var page = await fixture.RenderAsync(EngineFixture.Page("LaidOut"), "light");

        Assert.Contains(nameof(MeasureFails), throwing?.Message, StringComparison.Ordinal);
        Assert.Contains("valid", EngineFixture.Body(page), StringComparison.Ordinal);
        Assert.DoesNotContain("replaced", EngineFixture.Body(page), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-508")]
    public async Task TheFirstAnswerAfterAReloadKeepsAControlsEntranceAsync()
    {
        const string Source = "Pages/Entrance/Page.axaml";
        Assert.Null(await fixture.Engine.ReloadAsync(Source, Page("    <m:Entering Width=\"40\" Height=\"20\" Background=\"Red\" />\n"), TestContext.Current.CancellationToken));

        var first = await fixture.RenderAsync(EngineFixture.Page("Entrance"), "light");
        var again = await fixture.RenderAsync(EngineFixture.Page("Entrance"), "light");

        Assert.Contains("@starting-style", first.Css, StringComparison.Ordinal);
        Assert.Equal(again.Css, first.Css);
    }

    [Fact]
    [Trait("AC", "ENGINE-512")]
    public async Task APushedTextIsCompiledOnceAsync()
    {
        const string Source = "Pages/Built/Page.axaml";
        var page = EngineFixture.Page("Built");
        var cancellationToken = TestContext.Current.CancellationToken;

        var before = fixture.Sources.Compiles;
        Assert.Null(await fixture.Engine.ReloadAsync(Source, Page("    <TextBlock Text=\"first\" />\n    <TextBox Text=\"typed\" />\n"), cancellationToken));
        var pushed = fixture.Sources.Compiles - before;
        var renders = new List<string>();
        for (var render = 0; render < 4; render++)
        {
            renders.Add(EngineFixture.Body(await fixture.RenderAsync(page, render % 2 == 0 ? "light" : "dark")));
        }

        var shown = renders[0];
        await fixture.Engine.PostAsync(page, [null], PostedForms.Of(shown).SetItem(Controls.Names.Fields(shown)[0], "posted"), [], "light", cancellationToken);
        var built = fixture.Sources.Compiles - before;
        Assert.Null(await fixture.Engine.ReloadAsync(Source, Page("    <TextBlock Text=\"second\" />\n"), cancellationToken));
        var second = EngineFixture.Body(await fixture.RenderAsync(page, "light"));
        var again = EngineFixture.Body(await fixture.RenderAsync(page, "light"));

        Assert.Equal((1, 1), (pushed, built));
        Assert.All(renders, static body => Assert.Contains("first", body, StringComparison.Ordinal));
        Assert.Equal(2, fixture.Sources.Compiles - before);
        Assert.Contains("second", second, StringComparison.Ordinal);
        Assert.Equal(second, again);
    }

    [Fact]
    [Trait("AC", "ENGINE-513")]
    public async Task APushedPageShowsAControlOfItsOwnNotTheOneItsPushLaidOutAsync()
    {
        const string Source = "Pages/Headed/Page.axaml";

        Assert.Null(await fixture.Engine.ReloadAsync(Source, Page("    <TableView>\n      <TableView.Columns>\n        <TableViewColumn Width=\"48\">\n          <TableViewColumn.Header><CheckBox AutomationProperties.Name=\"Pick all\" /></TableViewColumn.Header>\n        </TableViewColumn>\n      </TableView.Columns>\n    </TableView>\n"), TestContext.Current.CancellationToken));
        var page = await fixture.RenderAsync(EngineFixture.Page("Headed"), "light");

        Assert.Contains("Pick all", EngineFixture.Body(page), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-449")]
    public async Task ASaveReadWhileItIsWrittenReportsNoFailureAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("aioros-saved-");
        var path = Path.Combine(folder.FullName, "Page.axaml");
        try
        {
            var reloaded = new List<string>();
            static XamlError? Fails(string xaml) => xaml.Contains("<Valid", StringComparison.Ordinal) ? null : new XamlError("does not load", 1, 1);

            await File.WriteAllTextAsync(path, string.Empty, cancellationToken);
            var empty = await SavedXaml.ReloadAsync(path, xaml => { reloaded.Add(xaml); return ValueTask.FromResult(Fails(xaml)); }, cancellationToken);

            await File.WriteAllTextAsync(path, "<Vali", cancellationToken);
            var finished = await SavedXaml.ReloadAsync(path, async xaml =>
            {
                reloaded.Add(xaml);
                if (xaml == "<Vali")
                {
                    await File.WriteAllTextAsync(path, "<Valid />", cancellationToken);
                }

                return Fails(xaml);
            }, cancellationToken);

            await File.WriteAllTextAsync(path, "<Broken", cancellationToken);
            var broken = await SavedXaml.ReloadAsync(path, xaml => { reloaded.Add(xaml); return ValueTask.FromResult(Fails(xaml)); }, cancellationToken);

            Assert.Null(empty);
            Assert.Equal(("<Valid />", (XamlError?)null), (finished?.Xaml, finished?.Failure));
            Assert.Equal("<Broken", broken?.Xaml);
            Assert.Equal("does not load", broken?.Failure?.Message);
            Assert.Equal(["<Vali", "<Valid />", "<Broken"], reloaded);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "ENGINE-450")]
    public async Task AReloadedPageResolvesTheTypesOfTheAppsReferencedAssembliesAsync()
    {
        const string Source = "Pages/Referenced/Page.axaml";
        const string Xaml = """
            <UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                         xmlns:h="using:Aioros.Avalonia.Hosting"
                         x:DataType="h:XamlSources">
              <StackPanel>
                <TextBlock Text="referenced types load" />
              </StackPanel>
            </UserControl>
            """;

        var failure = await fixture.Engine.ReloadAsync(Source, Xaml, TestContext.Current.CancellationToken);
        Assert.Null(failure);
        var page = await fixture.RenderAsync(EngineFixture.Page("Referenced"), "light");

        Assert.Contains("referenced types load", EngineFixture.Body(page), StringComparison.Ordinal);
    }
}

