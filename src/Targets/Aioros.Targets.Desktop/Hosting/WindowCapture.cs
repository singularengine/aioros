using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Aioros.Targets.Desktop.Hosting;

/// <summary>Saves a desktop window's frame for <see cref="DesktopHost.CaptureVariable"/>.</summary>
internal static class WindowCapture
{
    /// <summary>
    /// Saves the window's frame once the page has settled (<see cref="SettledFrames"/>): each frame comes a display frame
    /// after the last, on the app's clock, so its animations move on as they would on screen.
    /// </summary>
    public static async Task SaveAsync(Window window, string path, TimeProvider time)
    {
        using var frame = await SettledFrames.WaitAsync(
            () => window.CaptureRenderedFrame() is { } bitmap ? new CapturedFrame(bitmap) : null,
            static (a, b) => a.Pixels.AsSpan().SequenceEqual(b.Pixels),
            static () => PendingAnimations.Active,
            async () =>
            {
                await Task.Delay(TimeSpan.FromMilliseconds(16), time);
                Dispatcher.UIThread.RunJobs();
            });
        frame?.Bitmap.Save(path, PngBitmapEncoderOptions.Default);
        window.Close();
    }

    /// <summary>A rendered frame and a copy of its pixels to compare.</summary>
    private sealed class CapturedFrame : IDisposable
    {
        public CapturedFrame(global::Avalonia.Media.Imaging.WriteableBitmap bitmap)
        {
            Bitmap = bitmap;
            using var locked = bitmap.Lock();
            Pixels = new byte[locked.RowBytes * locked.Size.Height];
            System.Runtime.InteropServices.Marshal.Copy(locked.Address, Pixels, 0, Pixels.Length);
        }

        public global::Avalonia.Media.Imaging.WriteableBitmap Bitmap { get; }

        public byte[] Pixels { get; }

        public void Dispose() => Bitmap.Dispose();
    }
}
