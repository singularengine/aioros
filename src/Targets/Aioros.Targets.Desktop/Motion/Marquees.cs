using Aioros.Markup;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media;

namespace Aioros.Targets.Desktop.Motion;

/// <summary>
/// Moves a panel marked <c>a:Web.Marquee</c> left by half its width every period, without end, as the web does
/// (DESKTOP-103): its translation follows the window's animation frames, started again when its width changes or it
/// comes back after leaving its window, where it stops (DESKTOP-116).
/// </summary>
internal sealed class Marquees
{
    private static readonly AttachedProperty<double> WidthProperty = AvaloniaProperty.RegisterAttached<Marquees, Control, double>("Width");

    private Marquees()
    {
    }

    public static void Attach(Window window) =>
        window.LayoutUpdated += (_, _) =>
        {
            foreach (var panel in window.GetLogicalDescendants().OfType<Control>().Where(control => Web.GetMarquee(control) > 0 && control.IsEffectivelyVisible && control.Bounds.Width > 0 && Math.Abs(control.GetValue(WidthProperty) - control.Bounds.Width) > 0.5))
            {
                Start(panel);
            }
        };

    private static void Start(Control panel)
    {
        var width = panel.Bounds.Width;
        panel.SetValue(WidthProperty, width);
        var move = new TranslateTransform();
        panel.RenderTransform = move;
        Loops.Play(
            panel,
            TimeSpan.FromSeconds(Web.GetMarquee(panel)),
            () => ReferenceEquals(panel.RenderTransform, move),
            share =>
            {
                move.X = -share * width / 2;
                panel.InvalidateVisual();
            },
            () => panel.SetValue(WidthProperty, 0d));
    }
}
