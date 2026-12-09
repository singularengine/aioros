using Aioros.DevTools.Browser;

namespace Aioros.DevTools.Tests;

/// <summary>The Chromium the browser tests start: <c>AIOROS_CHROMIUM</c>, or <c>/usr/bin/chromium</c> as the other browser tests find it.</summary>
internal static class Browsers
{
    public static string Executable => Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium";

    public static Task<Chromium> LaunchAsync() => Chromium.LaunchAsync(new ChromiumOptions(Executable), TestContext.Current.CancellationToken);

    public static CancellationToken Cancel => TestContext.Current.CancellationToken;
}
