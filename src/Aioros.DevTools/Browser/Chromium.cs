using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Aioros.DevTools.Browser;

/// <summary>Where Chromium is: an <see cref="Executable"/>, or else <c>CHROMIUM</c>, or else the first Chromium on <see cref="SearchPath"/> (the <c>PATH</c> by default).</summary>
public sealed record ChromiumOptions(string? Executable = null, string? SearchPath = null);

/// <summary>
/// A headless Chromium this process started: <c>--headless=new</c> with a fresh profile, its DevTools socket on the
/// loopback address, and background throttling off so a page no one looks at keeps its timers and animations, as the
/// compatibility bench starts it (<c>bench/compat/browser.mjs</c>). Disposing it closes the browser and deletes the profile.
/// </summary>
public sealed partial class Chromium : IAsyncDisposable
{
    public const string Variable = "CHROMIUM";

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
        "--headless=new", "--no-sandbox", "--disable-gpu", "--hide-scrollbars", "--remote-debugging-port=0",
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
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var argument in Arguments)
        {
            start.ArgumentList.Add(argument);
        }

        start.ArgumentList.Add($"--user-data-dir={profile.FullName}");
        start.ArgumentList.Add("about:blank");
        var process = Process.Start(start)!;
        var log = new StringBuilder();
        Uri? endpoint = null;
        while (await process.StandardError.ReadLineAsync(cancellationToken) is { } line)
        {
            log.AppendLine(line);
            if (Listening().Match(line) is { Success: true } found)
            {
                endpoint = new Uri(found.Groups[1].Value);
                break;
            }
        }

        if (endpoint is null)
        {
            await EndAsync(process, profile, closing: false);
            throw new DevToolsException(DevToolsException.BrowserUnavailable, $"Chromium at '{executable}' did not start: {log}");
        }

        var drained = Task.WhenAll(process.StandardError.ReadToEndAsync(CancellationToken.None), process.StandardOutput.ReadToEndAsync(CancellationToken.None));
        try
        {
            return new Chromium(process, profile, await DevToolsBrowser.ConnectAsync(endpoint, cancellationToken), drained);
        }
        catch
        {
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

    [GeneratedRegex(@"DevTools listening on (ws://\S+)")]
    private static partial Regex Listening();
}
