using System.Globalization;

namespace Aioros.Generators.Tests.Pages;

public sealed class GestureEventGeneratorTests
{
    private const string Container = """
        namespace Avalonia.Controls
        {
            public class RefreshContainer : Control
            {
                public event System.EventHandler<Avalonia.Interactivity.RoutedEventArgs>? RefreshRequested;
            }
        }
        """;

    private const string CodeBehind = """
        using Avalonia.Controls;
        using Avalonia.Interactivity;

        namespace App.Pages;

        public partial class HomePage : UserControl
        {
            public HomePage()
            {
                Line.SwipeGesture += (_, _) => { };
            }

            private void OnHolding(object? sender, RoutedEventArgs e) { }

            private void OnEnded(object? sender, RoutedEventArgs e) { }

            private void OnRefresh(object? sender, RoutedEventArgs e) { }
        }
        """;

    private const string Xaml = """
        <StackPanel>
          <Border Holding="OnHolding" />
          <Border Name="Line" SwipeGestureEnded="OnEnded" />
          <RefreshContainer RefreshRequested="OnRefresh" />
        </StackPanel>
        """;

    private static GeneratorResult Run() =>
        new GeneratorHarness()
            .Source(WebEventGeneratorTests.Avalonia)
            .Source(Container)
            .Source(CodeBehind, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", Xaml, extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();

    [Fact]
    [Trait("AC", "GENERATOR-680")]
    public void HandlersOfAHoldASwipeAndAPullToRefreshAreNamedAtBuildTime()
    {
        var result = Run();
        var sites = result.Sources.Single(source => source.Contains("class AiorosHandlers", StringComparison.Ordinal)).Split('\n')
            .Select(static line => line.Trim()).Where(static line => line.StartsWith("new(typeof(", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList();
        const string page = "/app/Pages/Page.axaml";

        Assert.Equal(
            [
                $"new(typeof(global::App.Pages.HomePage), 'f') {{ File = @\"{page}\", Line = 6, Column = 4 }},",
                $"new(typeof(global::App.Pages.HomePage), 'n') {{ File = @\"{page}\", Line = 4, Column = 4 }},",
                $"new(typeof(global::App.Pages.HomePage), 's') {{ File = @\"{page}\", Line = 5, Column = 4 }},",
            ],
            sites);
        Assert.DoesNotContain(result.Diagnostics, static diagnostic => diagnostic.Id is "AIOROS066" or "AIOROS067");
    }

    [Fact]
    [Trait("AC", "GENERATOR-681")]
    public void ASwipesStepHandlerIsReportedAsRunningOnceTheSwipeEnds()
    {
        var warnings = Run().Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS105").ToList();

        var warning = Assert.Single(warnings);
        Assert.Equal(("Page.axaml.cs", 10), (Path.GetFileName(warning.Location.GetLineSpan().Path), warning.Location.GetLineSpan().StartLinePosition.Line + 1));
        Assert.Equal(Microsoft.CodeAnalysis.DiagnosticSeverity.Warning, warning.Severity);
        var message = warning.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("runs when the swipe is let go, once for each step the browser saw", message, StringComparison.Ordinal);
        Assert.Contains("does not follow the pointer while the swipe goes on", message, StringComparison.Ordinal);
    }
}
