using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// Closes the windows the app's code opens on the server while it handles a press (<c>new Window { … }.Show()</c> in a
/// click handler), which no visitor sees and which would stay open, held by the server, for every press; the build
/// reports the call (<c>AIOROS071</c>), since the desktop's second window has no web counterpart.
/// </summary>
internal static class StrayWindows
{
    public static IDisposable Closing()
    {
        var opened = new List<Window>();
        return new Scope(Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => opened.Add(window), RoutingStrategies.Direct), opened);
    }

    private sealed class Scope(IDisposable handler, List<Window> opened) : IDisposable
    {
        public void Dispose()
        {
            handler.Dispose();
            opened.ForEach(static window => window.Close());
        }
    }
}
