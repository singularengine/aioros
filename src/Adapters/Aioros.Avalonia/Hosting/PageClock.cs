using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The clock a page's window runs on while the engine realizes and writes it, or answers a post: a clock of its own that
/// never moves, so a transition or an animation started then (an overlay's entrance) stands at its start however long the
/// writing takes, and the page writes it as an entrance; the platform's clock, which moves with real time, would end a
/// short one before the writer reads it. A transition starts at the clock's next pulse, so <see cref="Begin"/> pulses it
/// again at the same time before the entrances are read. Avalonia keeps its clocks internal, so they are reached through
/// compile-time bound accessors, which throw if Avalonia renames them.
/// </summary>
internal static class PageClock
{
    private const string Base = "Avalonia.Animation.ClockBase, Avalonia.Base";
    private const string Interface = "Avalonia.Animation.IClock, Avalonia.Base";

    private static readonly AttachedProperty<object?> ClockProperty = AvaloniaProperty.RegisterAttached<Window, object?>("PageClock", typeof(PageClock));

    /// <summary>Sets the window's still clock, before the page joins it (its controls inherit it).</summary>
    public static void Still(Window window)
    {
        var clock = Create();
        SetClock(window, clock);
        Pulse(clock, TimeSpan.Zero);
        window.SetValue(ClockProperty, clock);
    }

    /// <summary>Starts, at the still clock's time, the transitions and animations begun since its last pulse in the window holding <paramref name="visual"/>.</summary>
    public static void Begin(Visual visual)
    {
        if (TopLevel.GetTopLevel(visual)?.GetValue(ClockProperty) is { } clock)
        {
            Pulse(clock, TimeSpan.Zero);
        }
    }

    /// <summary>
    /// Runs the page's own code handling an event (a button's <c>Click</c> in its code-behind) on a clock of its own: an
    /// animation the code starts (<c>Animation.RunAsync</c>) ends as it ends on the desktop once the handler returns
    /// (<see cref="Ended"/>), so the code awaiting it goes on (a flyer is removed, a count shown), and the window gets its
    /// still clock back, on which what a command opens (a prompt's mask) stands at its start for the answer's entrances.
    /// </summary>
    public static IDisposable? Running(Visual visual)
    {
        if (TopLevel.GetTopLevel(visual) is not Window window || window.GetValue(ClockProperty) is not { } still)
        {
            return null;
        }

        var clock = Create();
        SetClock(window, clock);
        Pulse(clock, TimeSpan.Zero);
        return new Ended(window, still, clock);
    }

    /// <summary>
    /// Ends what runs on a post's clock: the clock jumps past every finite animation and transition on it, as many times as
    /// the code that awaited one starts another (a flight, then a badge's pop), up to sixteen times, and the
    /// window's still clock is set back.
    /// </summary>
    private sealed class Ended(Window window, object still, object clock) : IDisposable
    {
        public void Dispose()
        {
            for (var round = 1; round <= MostRounds && HasSubscriptions(clock); round++)
            {
                Pulse(clock, Round * round);
                Dispatcher.UIThread.RunJobs();
            }

            SetClock(window, still);
        }

        private const int MostRounds = 16;

        private static readonly TimeSpan Round = TimeSpan.FromHours(1);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_HasSubscriptions")]
        private static extern bool HasSubscriptions([UnsafeAccessorType(Base)] object clock);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    [return: UnsafeAccessorType(Base)]
    private static extern object Create();

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Clock")]
    private static extern void SetClock(Animatable target, [UnsafeAccessorType(Interface)] object clock);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Pulse")]
    private static extern void Pulse([UnsafeAccessorType(Base)] object clock, TimeSpan time);
}
