using System.Diagnostics;
using Aioros.DevTools.Protocol;

namespace Aioros.DevTools.Browser;

/// <summary>Where Chromium is: an <see cref="Executable"/>, or else <c>CHROMIUM</c>, or else the first Chromium on <see cref="SearchPath"/> (the <c>PATH</c> by default).</summary>
public sealed record ChromiumOptions(string? Executable = null, string? SearchPath = null);

/// <summary>
/// A headless Chromium this process started: <c>--headless=new</c> with a fresh profile, driven over a pipe
/// (<c>--remote-debugging-pipe</c>, as Playwright and Puppeteer launch it) so it opens no DevTools port another process could
/// reach, and background throttling off so a page no one looks at keeps its timers and animations, as the
/// compatibility bench starts it (<c>bench/compat/browser.mjs</c>). Disposing it closes the browser and deletes the profile.
/// </summary>
public sealed class Chromium : IAsyncDisposable
{
    public const string Variable = "CHROMIUM";

    private const string Piped = "exec \"$0\" \"$@\" 3<&0 4>&1 0</dev/null 1>&2";

    private static readonly string[] Names = ["chromium", "chromium-browser", "google-chrome", "google-chrome-stable"];

    private readonly Process _process;

    private readonly Task _drained;

    private Chromium(Process process, DirectoryInfo profile, DevToolsBrowser browser, Task drained)
    {
        _process = process;
        Profile = profile;
        Browser = browser;
        _drained = drained;
    }

    /// <summary>The browser's DevTools connection.</summary>
    public DevToolsBrowser Browser { get; }

    /// <summary>The profile folder the browser was started with, deleted when it is disposed.</summary>
    public DirectoryInfo Profile { get; }

    /// <summary>The browser's process id.</summary>
    public int ProcessId => _process.Id;

    /// <summary>The arguments the browser is started with, before its profile folder.</summary>
    public static IReadOnlyList<string> Arguments { get; } =
    [
        "--headless=new", "--no-sandbox", "--disable-gpu", "--hide-scrollbars", "--remote-debugging-pipe",
        "--disable-dev-shm-usage", "--disable-background-timer-throttling", "--disable-renderer-backgrounding",
        "--disable-backgrounding-occluded-windows", "--no-first-run", "--no-default-browser-check",
    ];

    /// <summary>The Chromium <paramref name="variable"/> names if it exists, or else the first of the usual names on <paramref name="path"/>; none when neither is found.</summary>
    public static string? Find(string? variable, string? path)
    {
        if (!string.IsNullOrEmpty(variable))
        {
            return File.Exists(variable) ? variable : null;
        }

        foreach (var folder in (path ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var name in Names)
            {
                var candidate = Path.Combine(folder, name);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    /// <summary>Starts a headless Chromium and connects to it; <c>browser-unavailable</c> when none is found or it does not start.</summary>
    public static async Task<Chromium> LaunchAsync(ChromiumOptions? options, CancellationToken cancellationToken)
    {
        options ??= new ChromiumOptions();
        var executable = options.Executable ?? Find(Environment.GetEnvironmentVariable(Variable), options.SearchPath ?? Environment.GetEnvironmentVariable("PATH"));
        if (executable is null || !File.Exists(executable))
        {
            throw new DevToolsException(DevToolsException.BrowserUnavailable, executable is null
                ? $"No Chromium: {Variable} names none, and none of {string.Join(", ", Names)} is on the path."
                : $"No Chromium at '{executable}'.");
        }

        var profile = Directory.CreateTempSubdirectory("aioros-chromium-");
        var start = new ProcessStartInfo("/bin/sh") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in (string[])["-c", Piped, executable, .. Arguments, $"--user-data-dir={profile.FullName}", "about:blank"])
        {
            start.ArgumentList.Add(argument);
        }

        var process = Process.Start(start)!;
        var log = process.StandardError.ReadToEndAsync(CancellationToken.None);
        var connection = new DevToolsConnection(new PipeTransport(process.StandardOutput.BaseStream, process.StandardInput.BaseStream), ownsPage: false);
        connection.Start();
        var browser = new DevToolsBrowser(connection, TimeProvider.System);
        try
        {
            await browser.VersionAsync(cancellationToken);
            return new Chromium(process, profile, browser, log);
        }
        catch (DevToolsException failure)
        {
            await browser.DisposeAsync();
            await EndAsync(process, profile, closing: false);
            throw new DevToolsException(DevToolsException.BrowserUnavailable, $"Chromium at '{executable}' did not start: {failure.Message} {await log}");
        }
        catch
        {
            await browser.DisposeAsync();
            await EndAsync(process, profile, closing: false);
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        var closed = false;
        try
        {
            await Browser.CloseAsync(CancellationToken.None);
            closed = true;
        }
        catch (DevToolsException)
        {
        }

        await Browser.DisposeAsync();
        await EndAsync(_process, Profile, closed);
        await _drained;
    }

    private static async Task EndAsync(Process process, DirectoryInfo profile, bool closing)
    {
        if (!closing && !process.HasExited)
        {
            process.Kill(entireProcessTree: true);
        }

        await process.WaitForExitAsync(CancellationToken.None);
        process.Dispose();
        profile.Delete(recursive: true);
    }

}
