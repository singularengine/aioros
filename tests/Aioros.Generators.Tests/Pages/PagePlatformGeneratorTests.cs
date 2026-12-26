using Aioros.Pages;

namespace Aioros.Generators.Tests.Pages;

public sealed class PagePlatformGeneratorTests
{
    [Fact]
    [Trait("AC", "NATIVE-06")]
    public void AvaloniasOnPlatformIsReportedWhereTheWebRendersIt()
    {
        var result = new GeneratorHarness()
            .Xaml("Pages/markup/Page.axaml", "<TextBlock Text=\"{OnPlatform Default=a, Linux=b}\" />")
            .Xaml("Pages/element/Page.axaml", "<TextBlock><TextBlock.Text><OnPlatform Default=\"a\" Linux=\"b\" /></TextBlock.Text></TextBlock>")
            .Xaml("Pages/aioros/Page.axaml", "<TextBlock Text=\"{a:OnPlatform Default=a, Linux=b, Web=c}\" />")
            .Xaml("Pages/native/Page.axaml", "<TextBlock Text=\"{OnPlatform Default=a, Linux=b}\" />", extra: " a:Page.Platforms=\"Desktop\"")
            .Run();

        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS030").ToList();
        Assert.Equal(
            ["/app/Pages/element/Page.axaml(3,31)", "/app/Pages/markup/Page.axaml(3,14)"],
            warnings.Select(static warning => warning.Location.GetLineSpan()).Select(static span => $"{span.Path}({span.StartLinePosition.Line + 1},{span.StartLinePosition.Character + 1})").Order(StringComparer.Ordinal));
        Assert.All(warnings, warning => Assert.Equal(Microsoft.CodeAnalysis.DiagnosticSeverity.Warning, warning.Severity));
        Assert.All(warnings, warning => Assert.Contains("a:OnPlatform", warning.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
        Assert.All(warnings, warning => Assert.Contains("the server's operating system, never the visitor's, so every visitor gets the server's option or Default", warning.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "NATIVE-07")]
    public void PlatformsAreReadFromThePageRoot()
    {
        var result = new GeneratorHarness()
            .Xaml("Pages/files/Page.axaml", "<TextBlock />", extra: " a:Page.Platforms=\"Desktop\"")
            .Xaml("Pages/camera/Page.axaml", "<TextBlock />", extra: " a:Page.Platforms=\"Desktop, Mobile\"")
            .Xaml("Pages/plain/Page.axaml", "<TextBlock />")
            .Run();
        var pages = result.Pages(out _);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(PagePlatforms.Desktop, pages.Single(page => page.Route == "/files").Platforms);
        Assert.Equal(PagePlatforms.Desktop | PagePlatforms.Mobile, pages.Single(page => page.Route == "/camera").Platforms);
        Assert.Equal(PagePlatforms.All, pages.Single(page => page.Route == "/plain").Platforms);
        Assert.True(pages.Single(page => page.Route == "/files").NativeOnly);
        Assert.False(pages.Single(page => page.Route == "/plain").NativeOnly);

        var unknown = new GeneratorHarness().Xaml("Pages/files/Page.axaml", "<TextBlock />", extra: " a:Page.Platforms=\"Desktop, Watch\"").Run();
        var error = Assert.Single(unknown.Diagnostics, diagnostic => diagnostic.Id == "AIOROS031");
        Assert.Equal(Microsoft.CodeAnalysis.DiagnosticSeverity.Error, error.Severity);
        Assert.Contains("'Watch'", error.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains("Web, Desktop, Mobile", error.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NATIVE-08")]
    public void TheAppsStandInIsTheNativeOnlyPage()
    {
        var result = new GeneratorHarness()
            .Xaml("Pages/Layout.axaml", "<a:Outlet />")
            .Xaml("Pages/NativeOnly.axaml", "<TextBlock Text=\"Get the app\" />")
            .Xaml("Pages/files/Page.axaml", "<TextBlock />", extra: " a:Page.Platforms=\"Desktop\"")
            .Run();
        var pages = result.Pages(out var assembly);
        var standIn = (PageDefinition?)assembly.GetType("Aioros.Generated.AiorosPages")!.GetProperty("NativeOnly")!.GetValue(null);

        Assert.Empty(result.Diagnostics);
        Assert.DoesNotContain(pages, page => page.Source == "Pages/NativeOnly.axaml");
        Assert.NotNull(standIn);
        Assert.Equal("/_native-only", standIn.Route);
        Assert.Equal(["Pages/Layout.axaml"], standIn.Layouts.Select(layout => layout.Source));

        var without = new GeneratorHarness().Xaml("Pages/files/Page.axaml", "<TextBlock />").Run();
        without.Pages(out var plain);
        Assert.Null(plain.GetType("Aioros.Generated.AiorosPages")!.GetProperty("NativeOnly")!.GetValue(null));

        var hosted = new GeneratorHarness().Source(Host).Xaml("Pages/NativeOnly.axaml", "<TextBlock />").Xaml("Pages/Page.axaml", "<TextBlock />").Run().Load();
        var app = hosted.GetType("AiorosApplication")!.GetMethod("CreateBuilder")!.Invoke(null, [Array.Empty<string>()])!;
        Assert.Equal("/_native-only", ((PageDefinition?)app.GetType().GetProperty("NativeOnly")!.GetValue(app))?.Route);
    }

    private const string Host = """
        namespace Aioros.Hosting
        {
            public sealed record AiorosApp(
                System.Collections.Immutable.ImmutableArray<Aioros.Pages.PageDefinition> Pages,
                System.Func<System.Type>? ApplicationType,
                System.Reflection.Assembly Assembly,
                string ProjectDirectory,
                Aioros.Pages.PageDefinition? NotFound = null,
                Aioros.Pages.PageDefinition? Error = null)
            {
                public System.Collections.Immutable.ImmutableArray<Aioros.Runtime.Functions.ServerFunctionGroup> Functions { get; init; }

                public System.Collections.Immutable.ImmutableArray<Aioros.Runtime.Pages.NavigationInterface> Navigators { get; init; }

                public System.Collections.Immutable.ImmutableArray<Aioros.Runtime.Rendering.MemberAccessor> Accessors { get; init; }

                public Aioros.Pages.PageDefinition? NativeOnly { get; init; }
            }

            public static class AiorosHost
            {
                public static AiorosApp CreateBuilder(string[] args, AiorosApp app) => app;
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-653")]
    public void AvaloniasOnFormFactorIsReportedWhereTheWebRendersIt()
    {
        var result = new GeneratorHarness()
            .Xaml("Pages/markup/Page.axaml", "<StackPanel>\n  <TextBlock FontSize=\"{OnFormFactor Default=68, Mobile=44}\" />\n</StackPanel>")
            .Xaml("Pages/element/Page.axaml", "<TextBlock><TextBlock.FontSize><OnFormFactor Default=\"68\" Mobile=\"44\" /></TextBlock.FontSize></TextBlock>")
            .Xaml("Pages/plain/Page.axaml", "<TextBlock Text=\"OnFormFactor\" />")
            .Xaml("Pages/native/Page.axaml", "<TextBlock FontSize=\"{OnFormFactor Default=68, Mobile=44}\" />", extra: " a:Page.Platforms=\"Desktop\"")
            .Run();

        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS092").OrderBy(warning => warning.Location.GetLineSpan().Path, StringComparer.Ordinal).ToList();
        Assert.Equal(["/app/Pages/element/Page.axaml", "/app/Pages/markup/Page.axaml"], warnings.Select(warning => warning.Location.GetLineSpan().Path));
        Assert.Equal(4, warnings[1].Location.GetLineSpan().StartLinePosition.Line + 1);
        Assert.All(warnings, warning => Assert.Equal(Microsoft.CodeAnalysis.DiagnosticSeverity.Info, warning.Severity));
        Assert.All(warnings, warning => Assert.Contains("ContainerQuery", warning.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
        Assert.All(warnings, warning => Assert.Contains("the web renders the page for each visitor's form factor, read from the browser", warning.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "GENERATOR-654")]
    public void AStreamBindingIsReportedWhereTheWebRendersIt()
    {
        var result = new GeneratorHarness()
            .Xaml("Pages/night/Page.axaml", """
                <StackPanel>
                  <TextBlock Text="{Binding Feed^.Counted, StringFormat='{}{0}%'}" />
                  <TextBlock Text="{Binding Path=ExitPoll^, FallbackValue='Waiting'}" />
                  <TextBlock Text="{CompiledBinding Title, StringFormat='{}{0}^'}" />
                  <TextBlock><TextBlock.Text><MultiBinding StringFormat="{}{0}"><Binding Path="Feed^.Declared" /></MultiBinding></TextBlock.Text></TextBlock>
                </StackPanel>
                """)
            .Xaml("Pages/native/Page.axaml", "<TextBlock Text=\"{Binding Feed^}\" />", extra: " a:Page.Platforms=\"Desktop\"")
            .Xaml("Pages/live/Page.axaml", "<TextBlock Text=\"{Binding Feed^}\" />", extra: " a:Web.Live=\"True\"")
            .Run();

        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS093").OrderBy(warning => warning.Location.GetLineSpan().StartLinePosition.Line).ToList();
        var messages = warnings.Select(warning => warning.GetMessage(System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.Equal([4, 5, 7], warnings.Select(warning => warning.Location.GetLineSpan().StartLinePosition.Line + 1));
        Assert.All(warnings, warning => Assert.Equal("/app/Pages/night/Page.axaml", warning.Location.GetLineSpan().Path));
        Assert.StartsWith("'Feed^.Counted' reads a stream", messages[0], StringComparison.Ordinal);
        Assert.StartsWith("'ExitPoll^' reads a stream", messages[1], StringComparison.Ordinal);
        Assert.StartsWith("'Feed^.Declared' reads a stream", messages[2], StringComparison.Ordinal);
        Assert.Equal(14, warnings[0].Location.GetLineSpan().StartLinePosition.Character + 1);
        Assert.All(messages, message => Assert.Contains("marked a:Web.Live pushes each value the stream gives", message, StringComparison.Ordinal));
    }
}
