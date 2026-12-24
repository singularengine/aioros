using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Aioros.Targets.Desktop.Hosting;

/// <summary>
/// Opens the desktop app's window, or its design renderer, on Avalonia's thread, where nothing awaits it: a failure there
/// (a host that does not start, a style Avalonia refuses during the window's first layout) is logged as critical and ends
/// the app with exit code 1, instead of leaving the process running without a window or a word (DESKTOP-115).
/// </summary>
public static partial class DesktopOpening
{
    /// <summary>The exit code of an app whose window failed to open.</summary>
    public const int FailedExitCode = 1;

    /// <summary>Runs <paramref name="open"/>, logging through the app's logging and exiting through its desktop lifetime when it fails.</summary>
    public static Task OrExitAsync(Func<Task> open, IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var logger = (services.GetService(typeof(ILoggerFactory)) as ILoggerFactory)?.CreateLogger(typeof(DesktopHost).FullName!) ?? NullLogger.Instance;
        return OrExitAsync(open, logger, static code => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(code));
    }

    /// <summary>Runs <paramref name="open"/>; when it fails, logs the failure and calls <paramref name="exit"/> with <see cref="FailedExitCode"/>.</summary>
    public static async Task OrExitAsync(Func<Task> open, ILogger logger, Action<int> exit)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(exit);
        try
        {
            await open();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Failed(logger, error.Message, error);
            exit(FailedExitCode);
        }
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Critical, Message = "The desktop window could not open, so the app exits: {Reason}")]
    private static partial void Failed(ILogger logger, string reason, Exception error);
}
