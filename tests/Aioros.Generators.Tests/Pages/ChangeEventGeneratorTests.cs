namespace Aioros.Generators.Tests.Pages;

public sealed class ChangeEventGeneratorTests
{
    private const string Fields = """
        namespace Avalonia.Controls.Primitives
        {
            public class ToggleButton : Avalonia.Controls.Control
            {
                public event System.EventHandler<Avalonia.Interactivity.RoutedEventArgs>? IsCheckedChanged;
            }
            public class RangeBase : Avalonia.Controls.Control
            {
                public event System.EventHandler<System.EventArgs>? ValueChanged;
            }
        }
        namespace Avalonia.Controls
        {
            public class ToggleSwitch : Avalonia.Controls.Primitives.ToggleButton { }
            public class Slider : Avalonia.Controls.Primitives.RangeBase { }
            public class StackPanel : Control { }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-455")]
    public void AHandlerOfAFieldsChangeIsNamedAtBuildTimeSoTheFieldPostsAsItChanges()
    {
        var result = new GeneratorHarness()
            .Source(WebEventGeneratorTests.Avalonia)
            .Source(Fields)
            .Source("""
                using Avalonia.Controls;
                using Avalonia.Interactivity;

                namespace App.Pages;

                public partial class HomePage : UserControl
                {
                    private void OnTheme(object? sender, RoutedEventArgs e) { }

                    private void OnLevel(object? sender, System.EventArgs e) { }

                    private void OnName(object? sender, System.EventArgs e) { }
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                  <ToggleSwitch IsCheckedChanged="OnTheme" />
                  <Slider ValueChanged="OnLevel" />
                  <TextBox TextChanged="OnName" />
                </StackPanel>
                """, extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();
        var generated = result.Sources.Single(source => source.Contains("class AiorosHandlers", StringComparison.Ordinal));
        var sites = generated.Split('\n').Select(static line => line.Trim()).Where(static line => line.StartsWith("new(typeof(", StringComparison.Ordinal)).ToList();

        Assert.Equal(
            [
                "new(typeof(global::App.Pages.HomePage), 'C') { File = @\"/app/Pages/Page.axaml\", Line = 4, Column = 4 },",
                "new(typeof(global::App.Pages.HomePage), 'C') { File = @\"/app/Pages/Page.axaml\", Line = 5, Column = 4 },",
                "new(typeof(global::App.Pages.HomePage), 'C') { File = @\"/app/Pages/Page.axaml\", Line = 6, Column = 4 },",
            ],
            sites);
        Assert.DoesNotContain(result.Diagnostics, static diagnostic => diagnostic.Id is "AIOROS066" or "AIOROS067");
    }
}
