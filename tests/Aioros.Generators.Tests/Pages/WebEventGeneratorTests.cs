using System.Globalization;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.Pages;

public sealed class WebEventGeneratorTests
{
    private const string Avalonia = """
        namespace Avalonia
        {
            public class AvaloniaObject { }
            public class Visual : AvaloniaObject { }
        }
        namespace Avalonia.Interactivity
        {
            public class RoutedEventArgs : System.EventArgs { }
            public class RoutedEvent { }
            public class RoutedEvent<T> : RoutedEvent where T : RoutedEventArgs { }
            public class Interactive : Avalonia.Layout.Layoutable
            {
                public void AddHandler<T>(RoutedEvent<T> routedEvent, System.EventHandler<T> handler) where T : RoutedEventArgs { }
            }
        }
        namespace Avalonia.Layout
        {
            public class EffectiveViewportChangedEventArgs : System.EventArgs { }
            public class Layoutable : Avalonia.Visual
            {
                public event System.EventHandler<EffectiveViewportChangedEventArgs>? EffectiveViewportChanged;
            }
        }
        namespace Avalonia.Input
        {
            using Avalonia.Interactivity;
            public class PointerEventArgs : RoutedEventArgs { }
            public class PointerPressedEventArgs : PointerEventArgs { }
            public class PointerWheelEventArgs : PointerEventArgs { }
            public class TappedEventArgs : RoutedEventArgs { }
            public class KeyEventArgs : RoutedEventArgs { }
            public class GotFocusEventArgs : RoutedEventArgs { }
            public class DragEventArgs : RoutedEventArgs { }
            public enum DragDropEffects { None, Move }
            public class DataTransfer { }
            public class InputElement : Interactive
            {
                public static readonly RoutedEvent<PointerEventArgs> PointerMovedEvent = new();
                public static readonly RoutedEvent<PointerPressedEventArgs> PointerPressedEvent = new();
                public static readonly RoutedEvent<PointerEventArgs> PointerEnteredEvent = new();
                public static readonly RoutedEvent<PointerWheelEventArgs> PointerWheelChangedEvent = new();
                public static readonly RoutedEvent<TappedEventArgs> TappedEvent = new();
                public static readonly RoutedEvent<KeyEventArgs> KeyDownEvent = new();
                public static readonly RoutedEvent<GotFocusEventArgs> GotFocusEvent = new();
                public event System.EventHandler<PointerEventArgs>? PointerMoved;
                public event System.EventHandler<PointerPressedEventArgs>? PointerPressed;
                public event System.EventHandler<PointerEventArgs>? PointerEntered;
                public event System.EventHandler<PointerWheelEventArgs>? PointerWheelChanged;
                public event System.EventHandler<TappedEventArgs>? Tapped;
                public event System.EventHandler<KeyEventArgs>? KeyDown;
            }
            public static class DragDrop
            {
                public static readonly RoutedEvent<DragEventArgs> DragOverEvent = new();
                public static readonly RoutedEvent<DragEventArgs> DropEvent = new();
                public static System.Threading.Tasks.Task<DragDropEffects> DoDragDropAsync(PointerPressedEventArgs e, DataTransfer data, DragDropEffects effects) => System.Threading.Tasks.Task.FromResult(effects);
            }
        }
        namespace Avalonia.Controls
        {
            public class Control : Avalonia.Input.InputElement { }
            public class Border : Control { }
            public class Button : Control
            {
                public static readonly Avalonia.Interactivity.RoutedEvent<Avalonia.Interactivity.RoutedEventArgs> ClickEvent = new();
                public event System.EventHandler<Avalonia.Interactivity.RoutedEventArgs>? Click;
            }
            public class UserControl : Control { }
            public class Window : Control { }
        }
        """;

    private const string CodeBehind = """
        using Avalonia.Controls;
        using Avalonia.Input;
        using Avalonia.Interactivity;

        namespace App.Pages;

        public partial class HomePage : UserControl
        {
            public HomePage()
            {
                PointerWheelChanged += (_, _) => { };
                KeyDown += OnKey;
                EffectiveViewportChanged += (_, _) => { };
                PointerEntered += (_, _) => { };
                AddHandler(DragDrop.DragOverEvent, OnDragOver);
                AddHandler(InputElement.GotFocusEvent, (_, _) => { });
            }

            private void OnKey(object? sender, KeyEventArgs e) { }

            private void OnDragOver(object? sender, DragEventArgs e) { }

            private void OnMoved(object? sender, PointerEventArgs e) { }

            private async void OnGrip(object? sender, PointerPressedEventArgs e) => await DragDrop.DoDragDropAsync(e, new DataTransfer(), DragDropEffects.Move);

            private void OnPressed(object? sender, PointerPressedEventArgs e) { }

            private void OnDrop(object? sender, DragEventArgs e) { }

            private void OnTapped(object? sender, TappedEventArgs e) { }

            private void OnClick(object? sender, RoutedEventArgs e) { }
        }

        public partial class MainWindow : Window
        {
            public MainWindow() => PointerMoved += (_, _) => { };
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-442")]
    public void AHandlerOfAnInputEventTheWebDoesNotSendIsReported()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Source(CodeBehind, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                    <Border PointerMoved="OnMoved" />
                    <Border PointerPressed="OnGrip" />
                    <Border PointerPressed="OnPressed" DragDrop.Drop="OnDrop" Tapped="OnTapped" />
                    <Button Click="OnClick" />
                </StackPanel>
                """, extra: " x:Class=\"App.Pages.HomePage\"")
            .File("MainWindow.axaml", """
                <Window xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" x:Class="App.Pages.MainWindow" PointerMoved="OnMoved" />
                """)
            .Run();
        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS066")
            .Select(diagnostic => (Message: diagnostic.GetMessage(CultureInfo.InvariantCulture), diagnostic.Severity, File: Path.GetFileName(diagnostic.Location.GetLineSpan().Path), Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1))
            .OrderBy(warning => warning.File, StringComparer.Ordinal).ThenBy(warning => warning.Line)
            .ToList();

        Assert.Equal([("Page.axaml", 4), ("Page.axaml", 6), ("Page.axaml.cs", 11), ("Page.axaml.cs", 12), ("Page.axaml.cs", 16)], warnings.Select(warning => (warning.File, warning.Line)));
        Assert.All(warnings, warning => Assert.Equal(DiagnosticSeverity.Warning, warning.Severity));
        Assert.All(warnings, warning => Assert.Contains("but its handler does not run on the web and Aioros does not translate it", warning.Message, StringComparison.Ordinal));
        Assert.All(warnings, warning => Assert.Contains("Tapped, DoubleTapped, ContextRequested, KeyUp, PointerEntered, PointerExited, drag and drop and EffectiveViewportChanged", warning.Message, StringComparison.Ordinal));
        Assert.StartsWith("'PointerMoved' is handled here", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("one round trip per pointer move or wheel step", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("a:Web motion", warnings[0].Message, StringComparison.Ordinal);
        Assert.StartsWith("'PointerPressed' is handled here", warnings[1].Message, StringComparison.Ordinal);
        Assert.Contains("a press is sent only when its handler starts a drag", warnings[1].Message, StringComparison.Ordinal);
        Assert.StartsWith("'PointerWheelChanged' is handled here", warnings[2].Message, StringComparison.Ordinal);
        Assert.Contains("one round trip per pointer move or wheel step", warnings[2].Message, StringComparison.Ordinal);
        Assert.StartsWith("'KeyDown' is handled here", warnings[3].Message, StringComparison.Ordinal);
        Assert.Contains("bind the key with a KeyBinding, which the web runs, or handle KeyUp", warnings[3].Message, StringComparison.Ordinal);
        Assert.StartsWith("'GotFocus' is handled here", warnings[4].Message, StringComparison.Ordinal);
    }
}
