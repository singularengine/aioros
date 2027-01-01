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

    private const string Transforms = """
        namespace Avalonia
        {
            public class AvaloniaObject { }
            public class AvaloniaProperty { }
            public class StyledProperty<T> : AvaloniaProperty { }
            public class Visual : AvaloniaObject
            {
                public static readonly StyledProperty<Avalonia.Media.ITransform?> RenderTransformProperty = new();
                public static readonly StyledProperty<double> OpacityProperty = new();
            }
        }
        namespace Avalonia.Layout { public class Layoutable : Avalonia.Visual { } }
        namespace Avalonia.Controls
        {
            public class Control : Avalonia.Layout.Layoutable { }
            public class Decorator : Control { }
            public class Border : Decorator { }
            public class Panel : Control { }
            public class Grid : Panel { }
            public class Button : Control { }
            public class TextBlock : Control { }
        }
        namespace Avalonia.Controls.Shapes
        {
            public class Shape : Avalonia.Controls.Control { }
            public class Ellipse : Shape { }
            public class Rectangle : Shape { }
        }
        namespace Avalonia.Media
        {
            public interface ITransform { }
            public abstract class Transform : Avalonia.AvaloniaObject, ITransform { }
            public sealed class RotateTransform : Transform { public static readonly Avalonia.StyledProperty<double> AngleProperty = new(); }
            public sealed class ScaleTransform : Transform { public static readonly Avalonia.StyledProperty<double> ScaleXProperty = new(); }
            public sealed class SkewTransform : Transform { public static readonly Avalonia.StyledProperty<double> AngleXProperty = new(); }
            public sealed class TranslateTransform : Transform { public static readonly Avalonia.StyledProperty<double> XProperty = new(); }
        }
        """;

    private static string Animated(string selector, string property) => $"""
        <Style Selector="{selector}">
          <Style.Animations>
            <Animation Duration="0:0:1"><KeyFrame Cue="0%"><Setter Property="{property}" Value="0" /></KeyFrame><KeyFrame Cue="100%"><Setter Property="{property}" Value="1" /></KeyFrame></Animation>
          </Style.Animations>
        </Style>
        """;

    private static string Transformed(string selector) => $"""<Style Selector="{selector}"><Setter Property="RenderTransform" Value="translateX(40px)" /></Style>""";

    [Fact]
    [Trait("AC", "GENERATOR-439")]
    public void AKeyFrameTransformAnimationThatOverridesOtherStylesTransformsIsReported()
    {
        var result = new GeneratorHarness()
            .Source(Transforms)
            .Xaml("Pages/Page.axaml", $"""
                <Panel>
                    <Panel.Styles>
                        {Animated("Border.spin", "RotateTransform.Angle")}
                        <Style Selector="Border.slide">
                            <Setter Property="RenderTransform" Value="translateX(40px)" />
                            <Setter Property="Transitions"><Transitions><TransformOperationsTransition Property="RenderTransform" Duration="0:0:0.3" /></Transitions></Setter>
                        </Style>
                        {Animated("Decorator.pulse", "ScaleTransform.ScaleX")}
                        {Animated("Ellipse.blob", "TranslateTransform.X")}
                        {Transformed("Rectangle.moved")}
                        {Animated("Grid > Button.spin", "RotateTransform.Angle")}
                        {Transformed("Button.pressed")}
                        {Animated("Border.fade", "Opacity")}
                    </Panel.Styles>
                </Panel>
                """)
            .File("Styles/Motion.axaml", $"""
                <Styles xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                {Animated(":is(Control).wobble", "SkewTransform.AngleX")}
                </Styles>
                """)
            .Xaml("Pages/other/Page.axaml", $"""
                <Panel>
                    <Panel.Styles>
                        {Transformed("TextBlock.tilt")}
                        {Animated("Rectangle.turn", "RotateTransform.Angle")}
                    </Panel.Styles>
                </Panel>
                """)
            .Run();
        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS065")
            .Select(diagnostic => (Message: diagnostic.GetMessage(CultureInfo.InvariantCulture), diagnostic.Severity, File: Path.GetFileName(Path.GetDirectoryName(diagnostic.Location.GetLineSpan().Path)), Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, Column: diagnostic.Location.GetLineSpan().StartLinePosition.Character + 1))
            .OrderBy(warning => warning.File, StringComparer.Ordinal)
            .ToList();

        Assert.Equal([("Pages", 7, 60), ("Styles", 4, 60)], warnings.Select(warning => (warning.File!, warning.Line, warning.Column)));
        Assert.All(warnings, warning => Assert.Equal(DiagnosticSeverity.Warning, warning.Severity));
        Assert.All(warnings, warning => Assert.Contains("whether or not its classes match", warning.Message, StringComparison.Ordinal));
        Assert.All(warnings, warning => Assert.Contains("a TransformGroup of its own as its RenderTransform", warning.Message, StringComparison.Ordinal));
        Assert.All(warnings, warning => Assert.Contains("the RenderTransform the style 'Border.slide' sets, and any transition easing it, never shows", warning.Message, StringComparison.Ordinal));
        Assert.All(warnings, warning => Assert.Contains("such as a Decorator wrapping the content", warning.Message, StringComparison.Ordinal));
        Assert.StartsWith("The style 'Border.spin' animates 'RotateTransform.Angle' in its key frames: Avalonia attaches a style's animations to every Border", warnings[0].Message, StringComparison.Ordinal);
        Assert.StartsWith("The style ':is(Control).wobble' animates 'SkewTransform.AngleX' in its key frames: Avalonia attaches a style's animations to every Control", warnings[1].Message, StringComparison.Ordinal);
    }

    private static string Shimmer(string selector, string property) => $"""
        <Style Selector="{selector}">
          <Style.Animations>
            <Animation Duration="0:0:2" IterationCount="INFINITE">
              <KeyFrame Cue="0%"><Setter Property="{property}"><LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,0%"><GradientStop Color="Red" Offset="0" /><GradientStop Color="Blue" Offset="1" /></LinearGradientBrush></Setter></KeyFrame>
              <KeyFrame Cue="100%"><Setter Property="{property}"><LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,0%"><GradientStop Color="Blue" Offset="0" /><GradientStop Color="Red" Offset="1" /></LinearGradientBrush></Setter></KeyFrame>
            </Animation>
          </Style.Animations>
        </Style>
        """;

    [Fact]
    [Trait("AC", "GENERATOR-445")]
    public void AKeyFrameAnimationBetweenGradientsOverAStylesBrushIsReported()
    {
        var result = new GeneratorHarness()
            .Source(Transforms)
            .Xaml("Pages/Page.axaml", $"""
                <Panel>
                    <Panel.Styles>
                        {Shimmer("TextBlock.shine", "Foreground")}
                        <Style Selector="TextBlock.title"><Setter Property="Foreground"><LinearGradientBrush><GradientStop Color="Gold" Offset="0" /><GradientStop Color="Orange" Offset="1" /></LinearGradientBrush></Setter></Style>
                        {Shimmer("Button.glow", "Background")}
                        <Style Selector="Button.flat"><Setter Property="Background" Value="Red" /></Style>
                        {Shimmer("Grid.wash", "Background")}
                        <Style Selector="Grid.tint"><Setter Property="Background"><LinearGradientBrush><GradientStop Color="Gold" Offset="0" /></LinearGradientBrush></Setter></Style>
                        {Animated("Decorator.fade", "Opacity")}
                        <Style Selector="Decorator.ink"><Setter Property="Opacity" Value="0.5" /></Style>
                    </Panel.Styles>
                </Panel>
                """)
            .File("Styles/Motion.axaml", $"""
                <Styles xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                {Shimmer(":is(Control).aurora", "Foreground")}
                </Styles>
                """)
            .Xaml("Pages/other/Page.axaml", $"""
                <Panel>
                    <Panel.Styles>
                        {Shimmer("Button.wave", "Background")}
                    </Panel.Styles>
                </Panel>
                """)
            .Run();
        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS068")
            .Select(diagnostic => (Message: diagnostic.GetMessage(CultureInfo.InvariantCulture), diagnostic.Severity, File: Path.GetFileName(Path.GetDirectoryName(diagnostic.Location.GetLineSpan().Path)), Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1))
            .OrderBy(warning => warning.File, StringComparer.Ordinal).ThenBy(warning => warning.Line)
            .ToList();

        Assert.Equal([("Pages", 8), ("Pages", 17), ("Styles", 5)], warnings.Select(warning => (warning.File!, warning.Line)));
        Assert.All(warnings, warning => Assert.Equal(DiagnosticSeverity.Warning, warning.Severity));
        Assert.All(warnings, warning => Assert.Contains("throws InvalidCastException", warning.Message, StringComparison.Ordinal));
        Assert.All(warnings, warning => Assert.Contains("on the element itself", warning.Message, StringComparison.Ordinal));
        Assert.StartsWith("The style 'TextBlock.shine' animates 'Foreground' between gradient brushes in its key frames, and the style 'TextBlock.title' sets 'Foreground' on the TextBlock it matches", warnings[0].Message, StringComparison.Ordinal);
        Assert.StartsWith("The style 'Button.glow' animates 'Background' between gradient brushes in its key frames, and the style 'Button.flat' sets 'Background'", warnings[1].Message, StringComparison.Ordinal);
        Assert.StartsWith("The style ':is(Control).aurora' animates 'Foreground' between gradient brushes in its key frames, and the style 'TextBlock.title' sets 'Foreground'", warnings[2].Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "GENERATOR-447")]
    public void AGradientEveryAnimatedElementSetsItselfIsNotReported()
    {
        const string Gradient = """<TextBlock.Foreground><LinearGradientBrush><GradientStop Color="Gold" Offset="0" /></LinearGradientBrush></TextBlock.Foreground>""";
        var result = new GeneratorHarness()
            .Source(Transforms)
            .Xaml("Pages/Page.axaml", $"""
                <StackPanel>
                    <TextBlock Classes="headline" Text="Design in motion.">{Gradient}</TextBlock>
                    <TextBlock Classes="big headline" Text="Again">{Gradient}</TextBlock>
                    <TextBlock Classes="banner" Text="Sale">{Gradient}</TextBlock>
                    <TextBlock Classes="banner" Text="Plain" />
                </StackPanel>
                """)
            .File("Styles/Neon.axaml", $"""
                <Styles xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Style Selector="TextBlock"><Setter Property="Foreground" Value="White" /></Style>
                {Shimmer("TextBlock.headline", "Foreground")}
                {Shimmer("TextBlock.banner", "Foreground")}
                </Styles>
                """)
            .Run();
        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS068").Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)).ToList();

        var warning = Assert.Single(warnings);
        Assert.StartsWith("The style 'TextBlock.banner' animates 'Foreground'", warning, StringComparison.Ordinal);
        Assert.Contains("so the desktop fails to show the page holding it", warning, StringComparison.Ordinal);
        Assert.DoesNotContain("never opens", warning, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "GENERATOR-740")]
    public void AGradientResourceEveryAnimatedElementSetsIsNotReported()
    {
        var result = new GeneratorHarness()
            .Source(Transforms)
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                    <TextBlock Classes="shimmer" Foreground="{StaticResource ShimmerBrush}" Text="working" />
                    <TextBlock Classes="big shimmer" Foreground="{StaticResource ShimmerBrush}" Text="moving" />
                    <TextBlock Classes="glint" Foreground="{StaticResource ShimmerBrush}" Text="one" />
                    <TextBlock Classes="glint" Foreground="{StaticResource FaintBrush}" Text="two" />
                    <TextBlock Classes="sheen" Foreground="{StaticResource MixedBrush}" Text="three" />
                    <TextBlock Classes="gleam" Foreground="{Binding Tint}" Text="four" />
                </StackPanel>
                """)
            .File("App.axaml", """
                <Application xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                  <Application.Resources>
                    <ResourceDictionary>
                      <SolidColorBrush x:Key="FaintBrush" Color="#71717A" />
                      <LinearGradientBrush x:Key="ShimmerBrush"><GradientStop Color="Gold" Offset="0" /></LinearGradientBrush>
                      <LinearGradientBrush x:Key="MixedBrush"><GradientStop Color="Gold" Offset="0" /></LinearGradientBrush>
                    </ResourceDictionary>
                  </Application.Resources>
                </Application>
                """)
            .File("Styles/Theme.axaml", """
                <ResourceDictionary xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                  <SolidColorBrush x:Key="MixedBrush" Color="Gray" />
                </ResourceDictionary>
                """)
            .File("Styles/Proof.axaml", $"""
                <Styles xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Style Selector="TextBlock"><Setter Property="Foreground" Value="White" /></Style>
                {Shimmer("TextBlock.shimmer", "Foreground")}
                {Shimmer("TextBlock.glint", "Foreground")}
                {Shimmer("TextBlock.sheen", "Foreground")}
                {Shimmer("TextBlock.gleam", "Foreground")}
                </Styles>
                """)
            .Run();
        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS068").Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)).ToList();

        Assert.Equal(3, warnings.Count);
        Assert.StartsWith("The style 'TextBlock.glint' animates 'Foreground'", warnings[0], StringComparison.Ordinal);
        Assert.StartsWith("The style 'TextBlock.sheen' animates 'Foreground'", warnings[1], StringComparison.Ordinal);
        Assert.StartsWith("The style 'TextBlock.gleam' animates 'Foreground'", warnings[2], StringComparison.Ordinal);
    }
}
