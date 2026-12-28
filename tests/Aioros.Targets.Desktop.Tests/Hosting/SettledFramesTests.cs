using Aioros.Targets.Desktop.Hosting;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class SettledFramesTests
{
    [Fact]
    [Trait("AC", "DESKTOP-94")]
    public async Task ACaptureKeepsTheFirstFrameThePageSettlesOnAsync()
    {
        int[] animated = [10, 40, 70, 90, 100, 100, 100, 100, 100, 100, 100, 100];
        var (settled, moves, disposed, _) = await RunAsync(index => index < animated.Length ? animated[index] : 100);
        var (endless, endlessMoves, _, _) = await RunAsync(index => index);

        Assert.Equal((100, 4, 5 + SettledFrames.Stable), (settled!.Value, settled.Index, moves));
        Assert.Equal(moves - 1, disposed);
        Assert.Equal((SettledFrames.Limit - 1, SettledFrames.Limit), (endless!.Value, endlessMoves));
    }

    [Fact]
    [Trait("AC", "DESKTOP-95")]
    public async Task FramesTakenWhileAnimationsArePendingNeverSettleAsync()
    {
        int[] delayed = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 30, 60, 90, 100];
        var (settled, moves, disposed, taken) = await RunAsync(index => index < delayed.Length ? delayed[index] : 100, index => index < delayed.Length);
        var (endless, endlessMoves, _, endlessTaken) = await RunAsync(static _ => 0, static _ => true);

        Assert.Equal((100, 14, 15 + SettledFrames.Stable), (settled!.Value, settled.Index, moves));
        Assert.Equal((SettledFrames.Stable, SettledFrames.Stable + 1), (disposed, taken));
        Assert.Equal((0, SettledFrames.Limit - 1, SettledFrames.Limit, 1), (endless!.Value, endless.Index, endlessMoves, endlessTaken));
    }

    private static async Task<(Frame? Frame, int Moves, int Disposed, int Taken)> RunAsync(Func<int, int> pixels, Func<int, bool>? pending = null)
    {
        var moves = 0;
        var frames = new List<Frame>();
        var kept = await SettledFrames.WaitAsync(
            () =>
            {
                var frame = new Frame(moves - 1, pixels(moves - 1));
                frames.Add(frame);
                return frame;
            },
            static (a, b) => a.Value == b.Value,
            () => pending?.Invoke(moves - 1) ?? false,
            () =>
            {
                moves++;
                return Task.CompletedTask;
            });
        return (kept, moves, frames.Count(frame => frame.Disposed), frames.Count);
    }

    private sealed class Frame(int index, int value) : IDisposable
    {
        public int Index => index;

        public int Value => value;

        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }
}
