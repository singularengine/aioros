using Avalonia.Controls;

namespace Aioros.Targets.Desktop.Motion;

/// <summary>
/// Plays a motion without end on its window's animation frames: each frame passes the share of the period that has gone
/// by since the first, until <paramref name="playing"/> says the motion was replaced, or its control left its window, was
/// hidden or its window closed, which <paramref name="left"/> is told, so a hidden motion asks for no frames. An
/// Avalonia <c>Animation</c> without end cannot be run from code: <c>RunAsync</c> plays it but faults its task (DESKTOP-116).
/// </summary>
internal static class Loops
{
    public static void Play(Control control, TimeSpan period, Func<bool> playing, Action<double> frame, Action? left = null)
    {
        TimeSpan? first = null;
        void Next(TimeSpan now)
        {
            if (!playing())
            {
                return;
            }

            if (TopLevel.GetTopLevel(control) is not { IsVisible: true } window || !control.IsEffectivelyVisible)
            {
                left?.Invoke();
                return;
            }

            first ??= now;
            frame((now - first.Value).Ticks % period.Ticks / (double)period.Ticks);
            window.RequestAnimationFrame(Next);
        }

        TopLevel.GetTopLevel(control)?.RequestAnimationFrame(Next);
    }
}
