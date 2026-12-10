using System.Runtime.InteropServices;
using Aioros.Runtime.Design;
using Aioros.Targets.Desktop.Hosting;
using Aioros.Targets.Desktop.Navigation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;

namespace Aioros.Targets.Desktop.Design;

/// <summary>
/// One view of a renderer: a headless window with its own navigator, drawn by ticking its compositor once a frame, whose
/// pixels go to the view's ring when they change. It is awake from an open, a push or an input until <see cref="SettledFrames.Stable"/>
/// frames in a row change nothing while no animation runs, and draws nothing otherwise.
/// </summary>
internal sealed class NativeView : IDisposable
{
    private readonly PixelSize _size;

    private readonly byte[] _pixels;

    private readonly int _stride;

    private Task<int>? _awake;

    private bool _again;

    private TaskCompletionSource? _shown;

    private int _drawn;

    public NativeView(string id, Window window, DesktopNavigator navigator, FrameRingWriter ring)
    {
        Id = id;
        Window = window;
        Navigator = navigator;
        Ring = ring;
        _size = new PixelSize((int)window.Width, (int)window.Height);
        _stride = _size.Width * 4;
        _pixels = GC.AllocateArray<byte>(_stride * _size.Height, pinned: true);
    }

    public string Id { get; }

    public Window Window { get; }

    public DesktopNavigator Navigator { get; }

    public FrameRingWriter Ring { get; }

    public bool Closed { get; private set; }

    /// <summary>Keeps the view awake until its frames settle, writing each changed one; a wake while awake extends it.</summary>
    public Task<int> WakeAsync(IFrameClock clock, Action<FrameWritten> written, CancellationToken cancellationToken)
    {
        if (_awake is { IsCompleted: false } awake)
        {
            _again = true;
            return awake;
        }

        _awake = RunAsync(clock, written, cancellationToken);
        return _awake;
    }

    /// <summary>
    /// Wakes the view and completes once its page settled, or once it drew the frames a page changed once needs to settle
    /// while it keeps changing, as an endless animation does; the wake goes on until its own end.
    /// </summary>
    public async Task ShownAsync(IFrameClock clock, Action<FrameWritten> written, CancellationToken cancellationToken)
    {
        if (_shown is not { Task.IsCompleted: false })
        {
            _shown = new TaskCompletionSource();
        }

        _drawn = 0;
        var shown = _shown.Task;
        await await Task.WhenAny(WakeAsync(clock, written, cancellationToken), shown);
    }

    private async Task<int> RunAsync(IFrameClock clock, Action<FrameWritten> written, CancellationToken cancellationToken)
    {
        var count = 0;
        var unchanged = 0;
        for (var frame = 0; frame < SettledFrames.Limit && unchanged < SettledFrames.Stable; frame++)
        {
            if (_drawn > SettledFrames.Stable)
            {
                _shown?.TrySetResult();
            }

            await clock.NextAsync(cancellationToken);
            if (Closed)
            {
                break;
            }

            if (Draw() == FrameWrite.Written)
            {
                count++;
                unchanged = 0;
                written(new FrameWritten(Id, Ring.Sequence, _size.Width, _size.Height));
            }
            else
            {
                unchanged = PendingAnimations.Active || _again ? 0 : unchanged + 1;
            }

            _again = false;
            _drawn++;
        }

        return count;
    }

    private FrameWrite Draw()
    {
        using var frame = Rendered();
        using var locked = frame.Lock();
        var rows = Math.Min(_size.Height, locked.Size.Height);
        var row = Math.Min(_stride, locked.RowBytes);
        for (var y = 0; y < rows; y++)
        {
            Marshal.Copy(locked.Address + (y * locked.RowBytes), _pixels, y * _stride, row);
        }

        return Ring.Write(_pixels, _size.Width, _size.Height, _stride);
    }

    /// <summary>The view's frame as a PNG, drawn now, compressed for speed: the tool reads it once and keeps none.</summary>
    public byte[] Capture()
    {
        using var frame = Rendered();
        using var png = new MemoryStream();
        frame.Save(png, Fast);
        return png.ToArray();
    }

    private static readonly PngBitmapEncoderOptions Fast = new() { CompressionLevel = System.IO.Compression.CompressionLevel.Fastest };

    /// <summary>Lays the window out, commits it to its compositor and ticks the compositor once, which renders what changed into its frame.</summary>
    private WriteableBitmap Rendered()
    {
        Window.UpdateLayout();
        return Window.CaptureRenderedFrame() ?? throw new InvalidOperationException($"View '{Id}' has no rendered frame.");
    }

    public void Theme(string name) => Window.RequestedThemeVariant = DesktopRequests.Variant(name, Window.ActualThemeVariant);

    public bool Input(ViewInput input)
    {
        var at = new Point(input.X, input.Y);
        switch (input.Kind)
        {
            case "move":
                Window.MouseMove(at);
                return true;
            case "down":
                Window.MouseDown(at, MouseButton.Left);
                return true;
            case "up":
                Window.MouseUp(at, MouseButton.Left);
                return true;
            case "click":
                Window.MouseMove(at);
                Window.MouseDown(at, MouseButton.Left);
                Window.MouseUp(at, MouseButton.Left);
                return true;
            case "wheel":
                Window.MouseWheel(at, new Vector(input.DeltaX, input.DeltaY));
                return true;
            case "key" when Enum.TryParse<Key>(input.Key, ignoreCase: true, out var key):
                var physical = Enum.TryParse<PhysicalKey>(input.Key, ignoreCase: true, out var found) ? found : PhysicalKey.None;
                Window.KeyPress(key, RawInputModifiers.None, physical, input.Text);
                Window.KeyRelease(key, RawInputModifiers.None, physical, input.Text);
                return true;
            case "text" when input.Text is { Length: > 0 } text:
                Window.KeyTextInput(text);
                return true;
            default:
                return false;
        }
    }

    public void Dispose()
    {
        if (Closed)
        {
            return;
        }

        Closed = true;
        Window.Close();
        Ring.Dispose();
        File.Delete(Ring.Path);
    }
}
