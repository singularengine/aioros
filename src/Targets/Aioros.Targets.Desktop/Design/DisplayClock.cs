using Avalonia.Threading;

namespace Aioros.Targets.Desktop.Design;

/// <summary>A display frame on the app's clock, 16 ms, after which the UI thread's pending work has run.</summary>
public sealed class DisplayClock(TimeProvider time) : IFrameClock
{
    public static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(16);

    public async ValueTask NextAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Frame, time, cancellationToken);
        Dispatcher.UIThread.RunJobs();
    }
}
