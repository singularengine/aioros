using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.Pages;

public sealed class WebEventGeneratorTests
{
    internal const string Avalonia = """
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
                public event System.EventHandler<PointerEventArgs>? PointerExited;
                public event System.EventHandler<KeyEventArgs>? KeyUp;
                public event System.EventHandler<PointerWheelEventArgs>? PointerWheelChanged;
                public event System.EventHandler<TappedEventArgs>? Tapped;
                public event System.EventHandler<KeyEventArgs>? KeyDown;
                public event System.EventHandler<RoutedEventArgs>? Holding;
                public event System.EventHandler<RoutedEventArgs>? SwipeGesture;
                public event System.EventHandler<RoutedEventArgs>? SwipeGestureEnded;
                public bool Focus() => true;
                protected virtual void OnPointerPressed(PointerPressedEventArgs e) { }
            }
            public static class DragDrop
            {
                public static readonly RoutedEvent<DragEventArgs> DragOverEvent = new();
                public static readonly RoutedEvent<DragEventArgs> DropEvent = new();
                public static System.Threading.Tasks.Task<DragDropEffects> DoDragDropAsync(PointerPressedEventArgs e, DataTransfer data, DragDropEffects effects) => System.Threading.Tasks.Task.FromResult(effects);
            }
        }
        namespace Avalonia.LogicalTree
        {
            public static class LogicalExtensions
            {
                public static System.Collections.Generic.IEnumerable<Avalonia.AvaloniaObject> GetLogicalDescendants(this Avalonia.AvaloniaObject element) => [];
            }
        }
        namespace Avalonia.Controls
        {
            public class Classes : System.Collections.Generic.List<string> { }
            public class Control : Avalonia.Input.InputElement
            {
                public Classes Classes { get; } = new();
                public event System.EventHandler<Avalonia.Interactivity.RoutedEventArgs>? Loaded;
                public event System.EventHandler<System.EventArgs>? AttachedToVisualTree;
                protected virtual void OnAttachedToVisualTree(System.EventArgs e) { }
            }
            public static class ControlExtensions
            {
                public static void BringIntoView(this Control control) { }
            }
            public class ScrollViewer : Control
            {
                public event System.EventHandler<System.EventArgs>? ScrollChanged;
                public double Offset { get; set; }
                public void ScrollToEnd() { }
                public void ScrollToHome() { }
            }
            public class TextBox : Control { public event System.EventHandler<System.EventArgs>? TextChanged; }
            public class ItemsControl : Control
            {
                public void ScrollIntoView(int index) { }
                public Control? ContainerFromIndex(int index) => null;
            }
            public class ListBox : ItemsControl { }
            public class Border : Control { }
            public class Button : Control
            {
                public static readonly Avalonia.Interactivity.RoutedEvent<Avalonia.Interactivity.RoutedEventArgs> ClickEvent = new();
                public event System.EventHandler<Avalonia.Interactivity.RoutedEventArgs>? Click;
            }
            public class UserControl : Control { }
            public class Window : Control
            {
                public void Show() { }
            }
            public class MenuItem : Control
            {
                public static readonly Avalonia.Interactivity.RoutedEvent<Avalonia.Interactivity.RoutedEventArgs> ClickEvent = new();
                public event System.EventHandler<Avalonia.Interactivity.RoutedEventArgs>? Click;
            }
            public class CheckBox : Avalonia.Controls.Primitives.ToggleButton { }
            public class NativeMenuItem : Avalonia.AvaloniaObject
            {
                public event System.EventHandler? Click;
            }
        }
        namespace Avalonia.Controls.Primitives
        {
            public class ToggleButton : Avalonia.Controls.Button { }
        }
        namespace Avalonia.Controls.ApplicationLifetimes
        {
            public interface IClassicDesktopStyleApplicationLifetime
            {
                void Shutdown(int exitCode = 0);
            }
        }
        namespace Avalonia.Platform.Storage
        {
            public interface IStorageProvider
            {
                System.Threading.Tasks.Task<object?> SaveFilePickerAsync(object options);
                System.Threading.Tasks.Task<object?> OpenFilePickerAsync(object options);
                System.Threading.Tasks.Task<object?> OpenFolderPickerAsync(object options);
                bool CanOpen { get; }
                bool CanPickFolder { get; }
            }
        }
        namespace Avalonia.Rendering.Composition
        {
            public class CompositionObject
            {
                public object? ImplicitAnimations { get; set; }
                public void StartAnimation(string propertyName, object animation) { }
            }
        }
        namespace Avalonia.Threading
        {
            public class DispatcherTimer
            {
                public event System.EventHandler? Tick;
                public void Start() { }
                public static System.IDisposable Run(System.Func<bool> action, System.TimeSpan interval) => null!;
            }
        }
        namespace Avalonia.Input.Platform
        {
            public interface IClipboard { }
            public static class ClipboardExtensions
            {
                public static System.Threading.Tasks.Task SetTextAsync(this IClipboard clipboard, string? text) => System.Threading.Tasks.Task.CompletedTask;
                public static System.Threading.Tasks.Task<string?> TryGetTextAsync(this IClipboard clipboard) => System.Threading.Tasks.Task.FromResult<string?>(null);
            }
        }
        namespace Avalonia.Animation
        {
            public class Animation
            {
                public System.Threading.Tasks.Task RunAsync(Avalonia.Visual control) => System.Threading.Tasks.Task.CompletedTask;
            }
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
        Assert.All(warnings, warning => Assert.Contains("Tapped, DoubleTapped, ContextRequested, KeyUp, PointerEntered, PointerExited, Holding, a SwipeGestureRecognizer's SwipeGesture and SwipeGestureEnded, a RefreshContainer's RefreshRequested, drag and drop and EffectiveViewportChanged", warning.Message, StringComparison.Ordinal));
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

    private const string Sited = """
        using System.Collections.Generic;
        using System.Linq;
        using Avalonia.Controls;
        using Avalonia.Input;
        using Avalonia.LogicalTree;

        namespace App.Pages;

        public partial class HomePage : UserControl
        {
            private readonly Border Hover = new();

            public HomePage()
            {
                Hover.PointerEntered += (_, _) => { };
                AddHandler(DragDrop.DropEvent, (_, _) => { });
                foreach (var section in this.GetLogicalDescendants().OfType<Border>().Where(border => border.Classes.Contains("reveal")))
                {
                    section.EffectiveViewportChanged += (_, _) => { };
                }
            }

            private void OnTapped(object? sender, TappedEventArgs e) { }

            private async void OnGrip(object? sender, PointerPressedEventArgs e) => await DragDrop.DoDragDropAsync(e, new DataTransfer(), DragDropEffects.Move);
        }

        public sealed class Card : Border
        {
            public Card() => PointerExited += (_, _) => { };
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-444")]
    public void TheControlsTheAppsCodeHandlesEventsOfAreNamedAtBuildTime()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Source(Sited, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                   <Border Name="Hover" Tapped="OnTapped" />
                    <Border PointerPressed="OnGrip" />
                </StackPanel>
                """, extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();
        var generated = result.Sources.Single(source => source.Contains("class AiorosHandlers", StringComparison.Ordinal));
        var sites = generated.Split('\n').Select(static line => line.Trim()).Where(static line => line.StartsWith("new(typeof(", StringComparison.Ordinal)).ToList();
        const string page = "/app/Pages/Page.axaml";

        Assert.Equal(
            [
                $"new(typeof(global::App.Pages.HomePage), 't') {{ File = @\"{page}\", Line = 4, Column = 5 }},",
                $"new(typeof(global::App.Pages.HomePage), 'g') {{ File = @\"{page}\", Line = 5, Column = 6 }},",
                $"new(typeof(global::App.Pages.HomePage), 'e') {{ File = @\"{page}\", Line = 4, Column = 5 }},",
                "new(typeof(global::App.Pages.HomePage), 'r'),",
                "new(typeof(global::App.Pages.HomePage), 'v') { Of = typeof(global::Avalonia.Controls.Border), Class = \"reveal\" },",
                "new(typeof(global::App.Pages.Card), 'x'),",
            ],
            sites);
        Assert.Empty(result.Diagnostics.Where(static diagnostic => diagnostic.Id is "AIOROS066" or "AIOROS067"));
        Assert.Empty(result.WarningsAsErrors().Where(static diagnostic => diagnostic.Id != "CS0067"));
    }

    [Fact]
    [Trait("AC", "GENERATOR-448")]
    public void TheFocusAndTheScrollToTheEndAPagesCodeGivesNamedControlsAreNamedAtBuildTime()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Source("""
                using System;
                using System.Collections.Specialized;
                using Avalonia.Controls;

                namespace App.Pages;

                public partial class HomePage : UserControl
                {
                    public HomePage()
                    {
                        Composer.Loaded += (_, _) => Composer.Focus();
                        Search.AttachedToVisualTree += OnShown;
                        Scroller.Loaded += (_, _) => Scroller.ScrollToEnd();
                    }

                    private void OnShown(object? sender, EventArgs e) => Search.Focus();

                    private void OnMessages(object? sender, NotifyCollectionChangedEventArgs e) => Post(() => Scroller.ScrollToEnd());

                    private static void Post(Action action) => action();

                    protected override void OnAttachedToVisualTree(EventArgs e) => Focus();
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                  <ScrollViewer Name="Scroller" />
                  <TextBox Name="Composer" />
                  <TextBox Name="Search" />
                </StackPanel>
                """, extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();
        var generated = result.Sources.Single(source => source.Contains("class AiorosHandlers", StringComparison.Ordinal));
        var sites = generated.Split('\n').Select(static line => line.Trim()).Where(static line => line.StartsWith("new(typeof(", StringComparison.Ordinal)).ToList();
        const string page = "/app/Pages/Page.axaml";

        Assert.Equal(
            [
                $"new(typeof(global::App.Pages.HomePage), 'F') {{ File = @\"{page}\", Line = 5, Column = 4 }},",
                $"new(typeof(global::App.Pages.HomePage), 'E') {{ File = @\"{page}\", Line = 4, Column = 4 }},",
                $"new(typeof(global::App.Pages.HomePage), 'F') {{ File = @\"{page}\", Line = 6, Column = 4 }},",
                "new(typeof(global::App.Pages.HomePage), 'F'),",
            ],
            sites);
        Assert.Empty(result.Diagnostics.Where(static diagnostic => diagnostic.Id is "AIOROS066" or "AIOROS067" or "AIOROS069"));
    }

    [Fact]
    [Trait("AC", "GENERATOR-687")]
    public void AViewerAScrollChangedHandlerKeepsAtAnothersOffsetIsNamedWithTheViewerItFollows()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Source("""
                using Avalonia;
                using Avalonia.Controls;

                namespace App.Pages;

                public partial class StrandPage : UserControl
                {
                    private void OnStrandScrolled(object? sender, System.EventArgs e)
                    {
                        Gutter.Offset = new Vector(0, Strand.Offset.Y);
                        Ruler.Offset = Ruler.Offset.WithX(Strand.Offset.X);
                    }
                }

                public partial class MirrorPage : UserControl
                {
                    public MirrorPage() => Strand.ScrollChanged += (_, _) => Gutter.Offset = Strand.Offset;
                }

                public partial class CountedPage : UserControl
                {
                    private int _scrolls;

                    private void OnStrandScrolled(object? sender, System.EventArgs e)
                    {
                        _scrolls++;
                        Gutter.Offset = new Vector(0, Strand.Offset.Y);
                    }
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <Grid>
                  <ScrollViewer Name="Gutter" />
                  <ScrollViewer Name="Ruler" />
                  <ScrollViewer Name="Strand" ScrollChanged="OnStrandScrolled" />
                </Grid>
                """, extra: " x:Class=\"App.Pages.StrandPage\"")
            .Xaml("Pages/mirror/Page.axaml", """
                <Grid>
                  <ScrollViewer Name="Gutter" />
                  <ScrollViewer Name="Strand" />
                </Grid>
                """, extra: " x:Class=\"App.Pages.MirrorPage\"")
            .Xaml("Pages/counted/Page.axaml", """
                <Grid>
                  <ScrollViewer Name="Gutter" />
                  <ScrollViewer Name="Strand" ScrollChanged="OnStrandScrolled" />
                </Grid>
                """, extra: " x:Class=\"App.Pages.CountedPage\"")
            .Run();
        var generated = result.Sources.Single(source => source.Contains("class AiorosHandlers", StringComparison.Ordinal));
        var sites = generated.Split('\n').Select(static line => line.Trim()).Where(static line => line.StartsWith("new(typeof(", StringComparison.Ordinal)).ToList();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id is "AIOROS066" or "AIOROS069").Select(static diagnostic => diagnostic.Id + ":" + diagnostic.Location.GetLineSpan().Path).ToList();
        const string page = "/app/Pages/Page.axaml";
        const string mirror = "/app/Pages/mirror/Page.axaml";

        Assert.Equal(
            [
                $"new(typeof(global::App.Pages.StrandPage), 'V') {{ File = @\"{page}\", Line = 4, Column = 4, Leader = new(typeof(global::App.Pages.StrandPage), ' ') {{ File = @\"{page}\", Line = 6, Column = 4 }} }},",
                $"new(typeof(global::App.Pages.StrandPage), 'H') {{ File = @\"{page}\", Line = 5, Column = 4, Leader = new(typeof(global::App.Pages.StrandPage), ' ') {{ File = @\"{page}\", Line = 6, Column = 4 }} }},",
                $"new(typeof(global::App.Pages.MirrorPage), 'S') {{ File = @\"{mirror}\", Line = 4, Column = 4, Leader = new(typeof(global::App.Pages.MirrorPage), ' ') {{ File = @\"{mirror}\", Line = 5, Column = 4 }} }},",
            ],
            sites);
        Assert.Equal(["AIOROS066:/app/Pages/counted/Page.axaml", "AIOROS069:/app/Pages/Page.axaml.cs"], warnings.Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("AC", "GENERATOR-450")]
    public void ASubscriptionOnAnElementsNameThatAvaloniasGeneratorDeclaresIsFollowed()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Source("""
                using Avalonia.Controls;
                using Avalonia.Input;

                namespace App.Pages;

                public partial class HomePage : UserControl
                {
                    public HomePage()
                    {
                        Pad.Tapped += (_, _) => { };
                        Pad.PointerMoved += (_, _) => { };
                        Sheet.AddHandler(DragDrop.DropEvent, (_, _) => { });
                    }
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                  <Border Name="Pad" />
                  <Border Name="Sheet" DragDrop.AllowDrop="True" />
                </StackPanel>
                """, extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();
        var generated = result.Sources.Single(source => source.Contains("class AiorosHandlers", StringComparison.Ordinal));
        var sites = generated.Split('\n').Select(static line => line.Trim()).Where(static line => line.StartsWith("new(typeof(", StringComparison.Ordinal)).ToList();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS066").Select(static diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1).ToList();

        Assert.Equal(["new(typeof(global::App.Pages.HomePage), 't') { File = @\"/app/Pages/Page.axaml\", Line = 4, Column = 4 },", "new(typeof(global::App.Pages.HomePage), 'r') { File = @\"/app/Pages/Page.axaml\", Line = 5, Column = 4 },"], sites);
        Assert.Equal([11], warnings);
    }

    [Fact]
    [Trait("AC", "GENERATOR-449")]
    public void ACallThatMovesTheFocusOrTheScrollTheWebCannotFollowIsReported()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Source("""
                using Avalonia.Controls;
                using Avalonia.Input;

                namespace App.Pages;

                public partial class HomePage : UserControl
                {
                    private readonly TextBox Composer = new();
                    private readonly Border Row = new();
                    private readonly ListBox List = new();
                    private readonly ScrollViewer Scroller = new();

                    public HomePage()
                    {
                        Tapped += (_, _) => Composer.Focus();
                        Scroller.Loaded += (_, _) => Scroller.ScrollToHome();
                        Loaded += (_, _) => new Border().Focus();
                        Scroller.Tapped += (_, _) => Scroller.Offset = 120;
                        Scroller.Loaded += (_, _) => Scroller.Offset = 240;
                    }

                    private void OnScrollerLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
                    {
                        if (sender is ScrollViewer scroller)
                        {
                            scroller.Offset = 360;
                        }
                    }
                }

                public sealed class Pad : Border
                {
                    protected override void OnPointerPressed(PointerPressedEventArgs e) => Focus();
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                  <TextBox Name="Composer" />
                  <Border Name="Row" />
                  <ListBox Name="List" />
                  <ScrollViewer Name="Scroller" Loaded="OnScrollerLoaded" />
                </StackPanel>
                """, extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS069")
            .Select(static diagnostic => (Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.Severity, Message: diagnostic.GetMessage(CultureInfo.InvariantCulture)))
            .OrderBy(static warning => warning.Line)
            .ToList();
        var generated = result.Sources.Single(source => source.Contains("class AiorosHandlers", StringComparison.Ordinal));

        Assert.Equal([15, 16, 17, 18], warnings.Select(static warning => warning.Line));
        Assert.All(warnings, static warning => Assert.Equal(DiagnosticSeverity.Warning, warning.Severity));
        Assert.All(warnings, static warning => Assert.Contains("does not run in the browser", warning.Message, StringComparison.Ordinal));
        Assert.StartsWith("'Composer.Focus()' does not run in the browser: the focus a handler gives once the page is shown stays on the server", warnings[0].Message, StringComparison.Ordinal);
        Assert.StartsWith("'Scroller.ScrollToHome()' does not run in the browser: the browser keeps its own scroll", warnings[1].Message, StringComparison.Ordinal);
        Assert.Contains("cannot find new Border()", warnings[2].Message, StringComparison.Ordinal);
        Assert.StartsWith("'Scroller.Offset = …' does not run in the browser: the browser keeps its own scroll; bind the viewer's Offset to the model", warnings[3].Message, StringComparison.Ordinal);
        Assert.All(warnings, static warning => Assert.Contains("ScrollToEnd on a named ScrollViewer", warning.Message, StringComparison.Ordinal));
        Assert.DoesNotContain("'F'", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("'E'", generated, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "GENERATOR-500")]
    public void ABringIntoViewThePageCodeRequestsIsFollowedThroughAConditionalAccessToo()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Source("""
                using Avalonia.Controls;

                namespace App.Pages;

                public partial class HomePage : UserControl
                {
                    private readonly TextBox Composer = new();
                    private readonly Border Row = new();
                    private readonly ListBox List = new();

                    public HomePage()
                    {
                        Tapped += (_, _) => Row.BringIntoView();
                        Tapped += (_, _) => List.ContainerFromIndex(2)?.BringIntoView();
                        Tapped += (_, _) => List.ScrollIntoView(0);
                        Tapped += (_, _) => Composer.Focus();
                    }
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                  <TextBox Name="Composer" />
                  <Border Name="Row" />
                  <ListBox Name="List" />
                </StackPanel>
                """, extra: " x:Class=\"App.Pages.HomePage\"")
            .Source("""
                using Avalonia.Controls;

                namespace App.Pages;

                public partial class ReviewPage : UserControl
                {
                    public ReviewPage()
                    {
                        Tapped += (_, _) => Clauses.ContainerFromIndex(1)?.BringIntoView();
                        Tapped += (_, _) =>
                        {
                            if (Clauses.ContainerFromIndex(1) is { } row)
                            {
                                row.BringIntoView();
                            }
                        };
                    }
                }
                """, "Review/Page.axaml.cs")
            .Xaml("Review/Page.axaml", """
                <ItemsControl Name="Clauses" />
                """, extra: " x:Class=\"App.Pages.ReviewPage\"")
            .Run();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS069").ToList();
        var generated = result.Sources.Single(source => source.Contains("class AiorosHandlers", StringComparison.Ordinal));

        var warning = Assert.Single(warnings);
        Assert.Equal(16, warning.Location.GetLineSpan().StartLinePosition.Line + 1);
        Assert.StartsWith("'Composer.Focus()' does not run in the browser: the focus a handler gives once the page is shown stays on the server", warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Single(Regex.Matches(generated, "new\\(typeof\\(global::App\\.Pages\\.HomePage\\), 'B'\\),"));
        Assert.Single(Regex.Matches(generated, "new\\(typeof\\(global::App\\.Pages\\.ReviewPage\\), 'B'\\),"));
        Assert.DoesNotContain("'F'", generated, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "GENERATOR-446")]
    public void AHandlerOnAControlTheBuildCannotNameIsReported()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Source("""
                using System.Collections.Generic;
                using Avalonia.Controls;

                namespace App.Pages;

                public partial class HomePage : UserControl
                {
                    private readonly List<Border> _items = [];

                    public HomePage()
                    {
                        var made = new Border();
                        made.Tapped += (_, _) => { };
                        Found().KeyUp += (_, _) => { };
                        foreach (var item in _items)
                        {
                            item.EffectiveViewportChanged += (_, _) => { };
                        }
                    }

                    private Border Found() => new();
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", "<StackPanel />", extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS067")
            .Select(static diagnostic => (Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.Severity, Message: diagnostic.GetMessage(CultureInfo.InvariantCulture)))
            .OrderBy(static warning => warning.Line)
            .ToList();

        Assert.Equal([13, 14, 17], warnings.Select(static warning => warning.Line));
        Assert.All(warnings, static warning => Assert.Equal(DiagnosticSeverity.Warning, warning.Severity));
        Assert.StartsWith("'Tapped' is subscribed on made, which the build cannot find in the page", warnings[0].Message, StringComparison.Ordinal);
        Assert.StartsWith("'KeyUp' is subscribed on Found(),", warnings[1].Message, StringComparison.Ordinal);
        Assert.StartsWith("'EffectiveViewportChanged' is subscribed on item,", warnings[2].Message, StringComparison.Ordinal);
        Assert.All(warnings, static warning => Assert.Contains("so this handler does not run on the web", warning.Message, StringComparison.Ordinal));
        Assert.All(warnings, static warning => Assert.Contains("on an element with an x:Name, on the control itself (this)", warning.Message, StringComparison.Ordinal));
        var generated = result.Sources.Single(source => source.Contains("class AiorosHandlers", StringComparison.Ordinal));
        Assert.DoesNotContain("'F'", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("'E'", generated, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "GENERATOR-453")]
    public void ACallOrAnElementOnlyTheDesktopHasIsReported()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Source("""
                using Avalonia.Animation;
                using Avalonia.Controls;
                using Avalonia.Controls.ApplicationLifetimes;
                using Avalonia.Platform.Storage;

                namespace App.Pages;

                public sealed class GlanceWindow : Window { }

                public partial class HomePage : UserControl
                {
                    public async void Export(IStorageProvider storage, IClassicDesktopStyleApplicationLifetime desktop, Border flyer)
                    {
                        await storage.SaveFilePickerAsync(new object());
                        await storage.OpenFilePickerAsync(new object());
                        await new Animation().RunAsync(flyer);
                        new GlanceWindow().Show();
                        desktop.Shutdown();
                    }
                }

                public sealed class Glance : Window
                {
                    public Glance() => new GlanceWindow().Show();
                }

                public partial class Folders : UserControl
                {
                    public async void Choose(IStorageProvider storage)
                    {
                        if (storage is { CanPickFolder: true })
                        {
                            await storage.OpenFolderPickerAsync(new object());
                        }

                        if (storage.CanOpen)
                        {
                            await storage.OpenFilePickerAsync(new object());
                        }
                    }
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", "<StackPanel />", extra: " x:Class=\"App.Pages.HomePage\"")
            .File("App.axaml", """
                <Application xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" x:Class="App.App">
                  <TrayIcon.Icons>
                    <TrayIcons>
                      <TrayIcon ToolTipText="App" />
                    </TrayIcons>
                  </TrayIcon.Icons>
                </Application>
                """)
            .Run();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS071")
            .Select(static diagnostic => (File: System.IO.Path.GetFileName(diagnostic.Location.GetLineSpan().Path), Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.Severity, Message: diagnostic.GetMessage(CultureInfo.InvariantCulture)))
            .OrderBy(static warning => warning.File, StringComparer.Ordinal).ThenBy(static warning => warning.Line)
            .ToList();

        Assert.Equal([("App.axaml", 4), ("Page.axaml.cs", 14), ("Page.axaml.cs", 15), ("Page.axaml.cs", 16), ("Page.axaml.cs", 17), ("Page.axaml.cs", 18)], warnings.Select(static warning => (warning.File, warning.Line)));
        Assert.All(warnings, static warning => Assert.Equal(DiagnosticSeverity.Warning, warning.Severity));
        Assert.All(warnings, static warning => Assert.Contains("does nothing on the web", warning.Message, StringComparison.Ordinal));
        Assert.StartsWith("'TrayIcon' does nothing on the web: a tray icon", warnings[0].Message, StringComparison.Ordinal);
        Assert.StartsWith("'IStorageProvider.SaveFilePickerAsync()' does nothing on the web: the page's code runs on the server, which has no window of the visitor's to open a save dialog in", warnings[1].Message, StringComparison.Ordinal);
        Assert.Contains("a FilePicker lets the visitor choose a file", warnings[2].Message, StringComparison.Ordinal);
        Assert.Contains("declare the motion in XAML", warnings[3].Message, StringComparison.Ordinal);
        Assert.StartsWith("'new GlanceWindow()' does nothing on the web: the web shows one page", warnings[4].Message, StringComparison.Ordinal);
        Assert.StartsWith("'IClassicDesktopStyleApplicationLifetime.Shutdown()' does nothing on the web", warnings[5].Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "GENERATOR-457")]
    public void ACompositionAnimationSetUpInThePagesCodeIsReported()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Source("""
                using Avalonia.Controls;
                using Avalonia.Rendering.Composition;

                namespace App.Pages;

                public partial class HomePage : UserControl
                {
                    public void Glide(CompositionObject visual, object animations)
                    {
                        visual.ImplicitAnimations = animations;
                        visual.StartAnimation("Offset", animations);
                    }
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", "<StackPanel />", extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS071")
            .Select(static diagnostic => (Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.Severity, Message: diagnostic.GetMessage(CultureInfo.InvariantCulture)))
            .OrderBy(static warning => warning.Line)
            .ToList();

        Assert.Equal([10, 11], warnings.Select(static warning => warning.Line));
        Assert.All(warnings, static warning => Assert.Equal(DiagnosticSeverity.Warning, warning.Severity));
        Assert.StartsWith("'CompositionObject.ImplicitAnimations' does nothing on the web: the compositor animates the desktop's render thread", warnings[0].Message, StringComparison.Ordinal);
        Assert.StartsWith("'CompositionObject.StartAnimation()' does nothing on the web", warnings[1].Message, StringComparison.Ordinal);
        Assert.All(warnings, static warning => Assert.Contains("a:Web.TransitionName", warning.Message, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "GENERATOR-652")]
    public void ATimerAndAClipboardReadInThePagesCodeAreReported()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Source("""
                using Avalonia.Controls;
                using Avalonia.Input.Platform;
                using Avalonia.Threading;

                namespace App.Pages;

                public partial class HomePage : UserControl
                {
                    private readonly DispatcherTimer _timer = new();

                    public async System.Threading.Tasks.Task CopyAsync(IClipboard clipboard)
                    {
                        DispatcherTimer.Run(() => true, System.TimeSpan.FromSeconds(1));
                        await clipboard.SetTextAsync("copied");
                        _ = await clipboard.TryGetTextAsync();
                    }
                }
                """, "Pages/Page.axaml.cs")
            .Source("""
                namespace App.Views;

                public sealed class Treemap : Avalonia.Controls.Control
                {
                    private readonly Avalonia.Threading.DispatcherTimer _debounce = new();
                }
                """, "Views/Treemap.cs")
            .Xaml("Pages/Page.axaml", "<StackPanel />", extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS071")
            .Select(static diagnostic => (Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, Message: diagnostic.GetMessage(CultureInfo.InvariantCulture)))
            .OrderBy(static warning => warning.Line)
            .ToList();

        Assert.Equal([9, 13, 15], warnings.Select(static warning => warning.Line));
        Assert.StartsWith("'new DispatcherTimer()' does nothing on the web", warnings[0].Message, StringComparison.Ordinal);
        Assert.StartsWith("'DispatcherTimer.Run()' does nothing on the web", warnings[1].Message, StringComparison.Ordinal);
        Assert.All(warnings.Take(2), static warning => Assert.Contains("a:Web.Live", warning.Message, StringComparison.Ordinal));
        Assert.StartsWith("'ClipboardExtensions.TryGetTextAsync()' does nothing on the web", warnings[2].Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "GENERATOR-454")]
    public void AMenuItemsAndATogglesClickIsNamedAtBuildTimeAndANativeMenuItemsIsReported()
    {
        var result = new GeneratorHarness()
            .Source(Avalonia)
            .Source("""
                using Avalonia.Controls;
                using Avalonia.Interactivity;

                namespace App.Pages;

                public partial class HomePage : UserControl
                {
                    private readonly NativeMenuItem _tray = new();

                    public HomePage() => _tray.Click += (_, _) => { };

                    private void OnOpen(object? sender, RoutedEventArgs e) { }

                    private void OnSave(object? sender, RoutedEventArgs e) { }

                    private void OnNight(object? sender, RoutedEventArgs e) { }
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                  <MenuItem Header="Open" Click="OnOpen" />
                  <Button Click="OnSave" />
                  <ToggleButton Content="Night" Click="OnNight" />
                  <CheckBox Content="Wrap" Click="OnNight" />
                </StackPanel>
                """, extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();
        var generated = result.Sources.Single(source => source.Contains("class AiorosHandlers", StringComparison.Ordinal));
        var sites = generated.Split('\n').Select(static line => line.Trim()).Where(static line => line.StartsWith("new(typeof(", StringComparison.Ordinal)).ToList();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id is "AIOROS066" or "AIOROS067")
            .Select(static diagnostic => (diagnostic.Id, Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, Message: diagnostic.GetMessage(CultureInfo.InvariantCulture))).ToList();

        Assert.Equal(
            [
                "new(typeof(global::App.Pages.HomePage), 'l') { File = @\"/app/Pages/Page.axaml\", Line = 4, Column = 4 },",
                "new(typeof(global::App.Pages.HomePage), 'l') { File = @\"/app/Pages/Page.axaml\", Line = 6, Column = 4 },",
                "new(typeof(global::App.Pages.HomePage), 'l') { File = @\"/app/Pages/Page.axaml\", Line = 7, Column = 4 },",
            ],
            sites);
        Assert.Equal([("AIOROS066", 10)], warnings.Select(static warning => (warning.Id, warning.Line)));
        Assert.StartsWith("'NativeMenuItem.Click' is handled here, but its handler does not run on the web and Aioros does not translate it: a native menu", warnings[0].Message, StringComparison.Ordinal);
    }
}
