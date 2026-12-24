using Aioros.Avalonia.Hosting;
using Aioros.Targets.Desktop.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Aioros.Targets.Desktop.Tests.Motion;

public sealed class MarqueeTests(DesktopFixture fixture)
{
    private const string Source = "Pages/marquees/Page.axaml";

    private const string Xaml = """
        <UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:a="https://aioros.dev" xmlns:m="using:Aioros.Targets.Desktop.Tests.Navigation" x:DataType="m:Reloaded">
          <Border ClipToBounds="True">
            <StackPanel Name="Band" Orientation="Horizontal" HorizontalAlignment="Left" Spacing="8" a:Web.Marquee="2">
              <Border Width="100" Height="20" Background="Red" /><Border Width="100" Height="20" Background="Red" /><Border Width="100" Height="20" Background="Red" /><Border Width="100" Height="20" Background="Red" />
            </StackPanel>
          </Border>
        </UserControl>
        """;

    [Fact]
    [Trait("AC", "DESKTOP-103")]
    public async Task MarqueesMoveLeftOnEachFrameAsync()
    {
        var page = DesktopFixture.Page("/marquees", Source, _ => new Reloaded());
        var sources = new XamlSources(typeof(DesktopFixture).Assembly);
        sources.Override(Source, Xaml);

        var result = await fixture.OnUiAsync(async () =>
        {
            var (window, navigator) = DesktopFixture.Open(pages: [page], sources: sources);
            await navigator.NavigateAsync("/marquees");
            DesktopFixture.Settle(window);
            var band = window.GetVisualDescendants().OfType<StackPanel>().First(control => control.Name == "Band");
            Frame();
            var first = Offset(band);
            for (var frame = 0; frame < 6; frame++)
            {
                Frame();
            }

            var later = Offset(band);
            var width = band.Bounds.Width;
            window.Close();
            return (first, later, width);
        });

        Assert.True(result.later < result.first, $"{result.first} -> {result.later}");
        Assert.True(result.later >= -result.width / 2, $"{result.later} of {result.width}");
    }

    [Fact]
    [Trait("AC", "DESKTOP-116")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "S1215", Justification = "Whether a faulted task is left unobserved shows only once it is finalized, so the test collects.")]
    public async Task MarqueesAndSweepsStopWhenTheirPageLeavesAndLeaveNoFaultedTaskAsync()
    {
        const string Both = """
            <UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:a="https://aioros.dev" xmlns:m="using:Aioros.Targets.Desktop.Tests.Navigation" x:DataType="m:Reloaded">
              <StackPanel>
                <StackPanel Name="Band" Orientation="Horizontal" HorizontalAlignment="Left" a:Web.Marquee="2">
                  <Border Width="100" Height="20" Background="Red" /><Border Width="100" Height="20" Background="Red" />
                </StackPanel>
                <TextBlock Name="Swept" Text="Swept" Width="200" a:Web.Sweep="4">
                  <TextBlock.Foreground><LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,0%"><GradientStop Offset="0" Color="#7C3AED" /><GradientStop Offset="1" Color="#06B6D4" /></LinearGradientBrush></TextBlock.Foreground>
                </TextBlock>
              </StackPanel>
            </UserControl>
            """;
        const string Looping = "Looping animations must not use the Run method.";
        var page = DesktopFixture.Page("/looping", "Pages/looping/Page.axaml", _ => new Reloaded());
        var sources = new XamlSources(typeof(DesktopFixture).Assembly);
        sources.Override("Pages/looping/Page.axaml", Both);
        var faulted = 0;
        void Unobserved(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            if (e.Exception.InnerExceptions.Any(error => error.Message == Looping))
            {
                Interlocked.Increment(ref faulted);
            }
        }

        TaskScheduler.UnobservedTaskException += Unobserved;
        try
        {
            var moves = await fixture.OnUiAsync(async () =>
            {
                var (window, navigator) = DesktopFixture.Open(pages: [page, DesktopFixture.Page("/about", "Pages/about/Page.axaml", _ => null)], sources: sources);
                await navigator.NavigateAsync("/looping");
                DesktopFixture.Settle(window);
                var band = window.GetVisualDescendants().OfType<StackPanel>().First(control => control.Name == "Band");
                var text = window.GetVisualDescendants().OfType<TextBlock>().First(control => control.Name == "Swept");
                Frame();
                var start = (Offset(band), Swept(text));
                Frame();
                Frame();
                var shown = (Offset(band), Swept(text));
                await navigator.NavigateAsync("/about");
                DesktopFixture.Settle(window);
                Frame();
                var left = (Offset(band), Swept(text));
                Frame();
                Frame();
                var after = (Offset(band), Swept(text));
                await navigator.NavigateAsync("/looping");
                DesktopFixture.Settle(window);
                Frame();
                var again = PendingAnimations.Active;
                window.Close();
                Frame();
                return (start, shown, left, after, again, closed: PendingAnimations.Active);
            });
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.True(moves.shown.Item1 < moves.start.Item1 && moves.shown.Item2 > moves.start.Item2, $"{moves.start} -> {moves.shown}");
            Assert.Equal(moves.left, moves.after);
            Assert.Equal((true, false), (moves.again, moves.closed));
            Assert.Equal(0, Volatile.Read(ref faulted));
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= Unobserved;
        }
    }

    private static double Swept(TextBlock text) =>
        text.Foreground is Brush { Transform: TransformGroup group } ? group.Children.OfType<TranslateTransform>().Single().X : double.NaN;

    private static double Offset(Control control) => control.RenderTransform is TranslateTransform move ? move.X : double.NaN;

    private static void Frame()
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }
}
