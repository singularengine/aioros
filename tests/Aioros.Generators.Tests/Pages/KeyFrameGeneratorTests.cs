using System.Globalization;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.Pages;

public sealed class KeyFrameGeneratorTests
{
    private const string Avalonia = """
        namespace Avalonia
        {
            public class AvaloniaObject { }
            public class AvaloniaProperty { }
            public class StyledProperty<T> : AvaloniaProperty { }
            public struct Thickness { }
            public class Visual : AvaloniaObject
            {
                public static readonly StyledProperty<Avalonia.Media.ITransform?> RenderTransformProperty = new();
                public static readonly StyledProperty<double> OpacityProperty = new();
            }
        }
        namespace Avalonia.Layout
        {
            public enum HorizontalAlignment { Stretch, Left }
            public class Layoutable : Avalonia.Visual
            {
                public static readonly Avalonia.StyledProperty<HorizontalAlignment> HorizontalAlignmentProperty = new();
                public static readonly Avalonia.StyledProperty<Avalonia.Thickness> MarginProperty = new();
            }
        }
        namespace Avalonia.Controls
        {
            public class Control : Avalonia.Layout.Layoutable { }
            public class Border : Control
            {
                public static readonly Avalonia.StyledProperty<Avalonia.Media.IBrush?> BackgroundProperty = new();
            }
        }
        namespace Avalonia.Media
        {
            public interface ITransform { }
            public interface IBrush { }
            public abstract class Transform : Avalonia.AvaloniaObject, ITransform { }
            public sealed class RotateTransform : Transform
            {
                public static readonly Avalonia.StyledProperty<double> AngleProperty = new();
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-437")]
    public void AKeyFrameAvaloniaCannotAnimateIsReported()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Xaml("Pages/Page.axaml", """
                <Border Classes="spin e1">
                    <Border.Styles>
                        <Style Selector="Border.spin">
                            <Setter Property="RenderTransform" Value="rotate(45deg)" />
                            <Style.Animations>
                                <Animation Duration="0:0:1">
                                    <KeyFrame Cue="0%"><Setter Property="Opacity" Value="0" /><Setter Property="RotateTransform.Angle" Value="0" /></KeyFrame>
                                    <KeyFrame Cue="100%">
                                        <Setter Property="RenderTransform" Value="rotate(360deg)" />
                                        <Setter Property="Background" Value="Red" />
                                        <Setter Property="Margin" Value="4" />
                                    </KeyFrame>
                                </Animation>
                            </Style.Animations>
                        </Style>
                        <Style Selector=":is(Control).e1">
                            <Style.Animations>
                                <Animation Duration="0:0:1"><KeyFrame Cue="100%"><Setter Property="HorizontalAlignment" Value="Left" /></KeyFrame></Animation>
                            </Style.Animations>
                        </Style>
                        <Style Selector="Unknown.x">
                            <Style.Animations>
                                <Animation Duration="0:0:1"><KeyFrame Cue="100%"><Setter Property="RenderTransform" Value="rotate(1deg)" /></KeyFrame></Animation>
                            </Style.Animations>
                        </Style>
                    </Border.Styles>
                </Border>
                """)
            .Run();
        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS064")
            .Select(diagnostic => (Message: diagnostic.GetMessage(CultureInfo.InvariantCulture), diagnostic.Severity, Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, Column: diagnostic.Location.GetLineSpan().StartLinePosition.Character + 1))
            .OrderBy(warning => warning.Line)
            .ToList();

        Assert.Equal([(11, 33), (20, 74)], warnings.Select(warning => (warning.Line, warning.Column)));
        Assert.All(warnings, warning => Assert.Equal(DiagnosticSeverity.Warning, warning.Severity));
        Assert.All(warnings, warning => Assert.Contains("No animator registered for the property", warning.Message, StringComparison.Ordinal));
        Assert.All(warnings, warning => Assert.Contains("the desktop window never opens", warning.Message, StringComparison.Ordinal));
        Assert.Contains("'RenderTransform'", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("Avalonia.Media.ITransform", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("RotateTransform.Angle, ScaleTransform.ScaleX, TranslateTransform.X", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("'HorizontalAlignment'", warnings[1].Message, StringComparison.Ordinal);
        Assert.DoesNotContain("TransformGroup", warnings[1].Message, StringComparison.Ordinal);
    }
}
