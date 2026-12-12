using Avalonia.Controls;

namespace Aioros.Targets.Desktop.Hosting;

internal static class BrowserSignIn
{
    public static async Task OpenAsync(Window window, Uri address, CancellationToken cancellationToken)
    {
        await Console.Error.WriteLineAsync($"Sign in through the browser: {address}".AsMemory(), cancellationToken);
        _ = await window.Launcher.LaunchUriAsync(address);
    }
}
