using Aioros.Markup;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media;

namespace Aioros.Targets.Desktop.Motion;

/// <summary>
/// Sweeps the gradient foreground of a text marked <c>a:Web.Sweep</c> across its glyphs, as the web does (DESKTOP-101): the
/// text gets its own copy of the gradient, drawn twice as wide and repeating, moved one whole gradient to the right every
/// period on the window's animation frames, without end until the text leaves its window (DESKTOP-116), so the shared
/// brush it came from is left as it was.
/// </summary>
internal sealed class Sweeps
{
    private Sweeps()
    {
    }

    public static void Attach(Window window) =>
        window.LayoutUpdated += (_, _) =>
        {
            foreach (var text in window.GetLogicalDescendants().OfType<TextBlock>().Where(text => Web.GetSweep(text) > 0 && text.IsEffectivelyVisible && text.Bounds.Width > 0 && text.Foreground is GradientBrush and not GradientBrush { Transform: TransformGroup }))
            {
                Start(text);
            }
        };

    private static void Start(TextBlock text)
    {
        var source = (GradientBrush)text.Foreground!;
        var brush = Copy(source);
        var move = new TranslateTransform();
        brush.Transform = new TransformGroup { Children = { new ScaleTransform(2, 1), move } };
        brush.TransformOrigin = RelativePoint.TopLeft;
        brush.SpreadMethod = GradientSpreadMethod.Repeat;
        text.Foreground = brush;
        var width = text.Bounds.Width;
        Loops.Play(
            text,
            TimeSpan.FromSeconds(Web.GetSweep(text)),
            () => ReferenceEquals(text.Foreground, brush),
            share =>
            {
                move.X = share * width * 2;
                text.InvalidateVisual();
            },
            () => text.Foreground = source);
    }

    private static GradientBrush Copy(GradientBrush source)
    {
        GradientBrush copy = source switch
        {
            LinearGradientBrush linear => new LinearGradientBrush { StartPoint = linear.StartPoint, EndPoint = linear.EndPoint },
            RadialGradientBrush radial => new RadialGradientBrush { Center = radial.Center, GradientOrigin = radial.GradientOrigin, RadiusX = radial.RadiusX, RadiusY = radial.RadiusY },
            ConicGradientBrush conic => new ConicGradientBrush { Center = conic.Center, Angle = conic.Angle },
            _ => new LinearGradientBrush(),
        };
        foreach (var stop in source.GradientStops)
        {
            copy.GradientStops.Add(new GradientStop(stop.Color, stop.Offset));
        }

        copy.Opacity = source.Opacity;
        return copy;
    }
}
