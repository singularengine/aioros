using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Events;

/// <summary>
/// The element under a posted point, which Avalonia's input makes an event's source: the topmost visible, hit-testable and
/// enabled element inside the control the post names, found on the server's layout from the point the browser saw, scaled
/// from the element's size in the browser to its size on the server. A panel or a border without a background is passed
/// through, as Avalonia's hit test passes through what draws nothing. The server's window is never shown, so Avalonia's own
/// hit test, which reads the rendered scene, has nothing to read; this one walks the laid-out tree with public API.
/// </summary>
internal static class HitTargets
{
    /// <summary>The element under the point (<c>x,y</c> on the control in the browser, whose size there is <paramref name="size"/>), or the control itself.</summary>
    public static (Interactive Element, Point At) At(Control control, Point at, Size? size)
    {
        var point = Scaled(control, at, size);
        return Find(control, point) is { } hit && control.TranslatePoint(point, hit) is { } local ? (hit, local) : (control, point);
    }

    /// <summary>The first focusable element at or around the element under the point, inside the control, as the element a key goes to.</summary>
    public static Interactive Focused(Control control, Point at, Size? size)
    {
        var (hit, _) = At(control, at, size);
        return (hit as Visual)?.GetSelfAndVisualAncestors().TakeWhile(visual => visual != control).OfType<InputElement>().FirstOrDefault(static element => element.Focusable) ?? (Interactive)control;
    }

    private static Point Scaled(Control control, Point at, Size? size) =>
        size is { Width: > 0, Height: > 0 } browser && control.Bounds.Width > 0 && control.Bounds.Height > 0
            ? new Point(at.X * control.Bounds.Width / browser.Width, at.Y * control.Bounds.Height / browser.Height)
            : at;

    private static Interactive? Find(Visual visual, Point point)
    {
        if (!visual.IsVisible || visual is InputElement { IsHitTestVisible: false } or InputElement { IsEffectivelyEnabled: false }
            || (visual.ClipToBounds && !new Rect(visual.Bounds.Size).Contains(point)))
        {
            return null;
        }

        foreach (var child in visual.GetVisualChildren().Select(static (child, index) => (child, index)).OrderByDescending(static pair => pair.child.ZIndex).ThenByDescending(static pair => pair.index))
        {
            if (visual.TranslatePoint(point, child.child) is { } inner && Find(child.child, inner) is { } found)
            {
                return found;
            }
        }

        return visual is Interactive interactive && Draws(visual) && new Rect(visual.Bounds.Size).Contains(point) ? interactive : null;
    }

    private static bool Draws(Visual visual) => visual switch
    {
        Panel panel => panel.Background is not null,
        Border border => border.Background is not null || border.BorderBrush is not null,
        ContentPresenter presenter => presenter.Background is not null,
        TemplatedControl templated => templated.Background is not null,
        _ => true,
    };
}
