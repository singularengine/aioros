using System.Globalization;

namespace Aioros.Generators.Tests.Pages;

public sealed class WebOverrideGeneratorTests
{
    private const string Controls = """
        namespace Avalonia.Controls.Primitives
        {
            public class TemplateAppliedEventArgs : System.EventArgs { }
            public class TemplatedControl : Avalonia.Controls.Control
            {
                protected virtual void OnApplyTemplate(TemplateAppliedEventArgs e) { }
            }
            public class RangeBase : TemplatedControl { }
        }
        namespace Avalonia.Animation
        {
            public interface IPageTransition
            {
                System.Threading.Tasks.Task Start(Avalonia.Visual? from, Avalonia.Visual? to, bool forward, System.Threading.CancellationToken cancellationToken);
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-456")]
    public void AnInputMethodAControlOverridesAndAPageTransitionOfItsOwnAreReported()
    {
        var result = new GeneratorHarness()
            .Source(WebEventGeneratorTests.Avalonia.Replace("protected virtual void OnPointerPressed(PointerPressedEventArgs e) { }", "protected virtual void OnPointerPressed(PointerPressedEventArgs e) { } protected virtual void OnPointerMoved(PointerEventArgs e) { } protected virtual void OnKeyDown(KeyEventArgs e) { }", StringComparison.Ordinal))
            .Source(Controls)
            .Source("""
                using Avalonia.Controls;
                using Avalonia.Controls.Primitives;
                using Avalonia.Input;

                namespace App.Views;

                public sealed class Knob : RangeBase
                {
                    protected override void OnPointerMoved(PointerEventArgs e) { }

                    protected override void OnKeyDown(KeyEventArgs e) { }
                }

                public sealed class Pad : TemplatedControl
                {
                    protected override void OnPointerPressed(PointerPressedEventArgs e) { }

                    protected override void OnApplyTemplate(TemplateAppliedEventArgs e) { }
                }

                public sealed class Shell : Window
                {
                    protected override void OnKeyDown(KeyEventArgs e) { }
                }

                public sealed class SlideFade : Avalonia.Animation.IPageTransition
                {
                    public System.Threading.Tasks.Task Start(Avalonia.Visual? from, Avalonia.Visual? to, bool forward, System.Threading.CancellationToken cancellationToken) => System.Threading.Tasks.Task.CompletedTask;
                }
                """, "Views/Controls.cs")
            .Run();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id is "AIOROS072" or "AIOROS073")
            .Select(static diagnostic => (diagnostic.Id, Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, Message: diagnostic.GetMessage(CultureInfo.InvariantCulture))).ToList();

        Assert.Equal([("AIOROS072", 9), ("AIOROS072", 11), ("AIOROS072", 16), ("AIOROS073", 26)], warnings.Select(static warning => (warning.Id, warning.Line)));
        Assert.StartsWith("'Knob.OnPointerMoved' does not run on the web: the web writes a range control of the app's as its template over a native range input", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("posts its Value", warnings[1].Message, StringComparison.Ordinal);
        Assert.StartsWith("'Pad.OnPointerPressed' does not run on the web: the browser sends no pointer, key or focus input to a control's override; handle Tapped", warnings[2].Message, StringComparison.Ordinal);
        Assert.StartsWith("'SlideFade' plays its own Start on the desktop", warnings[3].Message, StringComparison.Ordinal);
        Assert.Contains("CompositePageTransition", warnings[3].Message, StringComparison.Ordinal);
    }
}
