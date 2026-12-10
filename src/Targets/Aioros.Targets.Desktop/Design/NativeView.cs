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
/// One view of a renderer: a headless window with its own navigator, drawn into one reused bitmap whose pixels go to the
/// view's ring when they change. It is awake from an open, a push or an input until <see cref="SettledFrames.Stable"/>
/// frames in a row change nothing while no animation runs, and draws nothing otherwise.
/// </summary>
internal sealed class NativeView : IDisposable
{
    private readonly RenderTargetBitmap _target;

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
        var size = new PixelSize((int)window.Width, (int)window.Height);
        _target = new RenderTargetBitmap(size, new Vector(96, 96));
        _stride = size.Width * 4;
        _pixels = GC.AllocateArray<byte>(_stride * size.Height, pinned: true);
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
                written(new FrameWritten(Id, Ring.Sequence, _target.PixelSize.Width, _target.PixelSize.Height));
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
        Window.UpdateLayout();
        _target.Render(Window);
        _target.CopyPixels(new PixelRect(_target.PixelSize), Marshal.UnsafeAddrOfPinnedArrayElement(_pixels, 0), _pixels.Length, _stride);
        return Ring.Write(_pixels, _target.PixelSize.Width, _target.PixelSize.Height, _stride);
    }

    /// <summary>The view's frame as a PNG, drawn now and compressed for speed: the tool reads it once and keeps none.</summary>
    public byte[] Capture()
    {
        Window.UpdateLayout();
        _target.Render(Window);
        using var png = new MemoryStream();
        _target.Save(png, Fast);
        return png.ToArray();
    }

    private static readonly PngBitmapEncoderOptions Fast = new() { CompressionLevel = System.IO.Compression.CompressionLevel.Fastest };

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
        _target.Dispose();
        Ring.Dispose();
        File.Delete(Ring.Path);
    }
}
