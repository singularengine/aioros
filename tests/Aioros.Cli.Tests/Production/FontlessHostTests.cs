using System.Net;

namespace Aioros.Cli.Tests.Production;

public sealed partial class ProductionAppTests
{
    [Fact]
    [Trait("AC", "PRODUCTION-45")]
    public async Task AServerThatSeesNoFontAnswersItsPagesAndIsReadyAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var work = Directory.CreateTempSubdirectory("aioros-fontless-");
        try
        {
            var app = await FontlessAsync(work.FullName);

            using var server = Start(app, "Fontless.dll", ("FONTCONFIG_FILE", await NoFontsAsync(work.FullName)));
            var origin = await ListeningAsync(server, cancellation);
            using var client = new HttpClient { BaseAddress = new Uri(origin) };
            using var page = await client.GetAsync(new Uri("/", UriKind.Relative), cancellation);
            var body = await page.Content.ReadAsStringAsync(cancellation);
            using var health = await client.GetAsync(new Uri("/health", UriKind.Relative), cancellation);
            var status = await health.Content.ReadAsStringAsync(cancellation);
            server.Kill(entireProcessTree: true);

            Assert.True(page.StatusCode == HttpStatusCode.OK, body);
            Assert.Contains("Rendered without system fonts", body, StringComparison.Ordinal);
            Assert.Equal((HttpStatusCode.OK, "Healthy"), (health.StatusCode, status));
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "DESKTOP-165")]
    public async Task ADesktopAppOnAHostWithNoFontOpensInInterAsync()
    {
        var work = Directory.CreateTempSubdirectory("aioros-fontless-");
        try
        {
            var app = await FontlessAsync(work.FullName);
            var frame = Path.Combine(work.FullName, "frame.png");

            var opened = await DotnetAsync(app, [("FONTCONFIG_FILE", await NoFontsAsync(work.FullName)), ("AIOROS_DESKTOP_HEADLESS", "1"), ("AIOROS_DESKTOP_CAPTURE", frame)], Path.Combine(app, "Fontless.dll"), "--desktop");

            Assert.True(opened.Exit == 0, opened.Output);
            Assert.True(new FileInfo(frame) is { Exists: true, Length: > 0 }, opened.Output);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static async Task<string> FontlessAsync(string work)
    {
        var app = Path.Combine(work, "app");
        var published = await DotnetAsync(Root(AppContext.BaseDirectory), "publish", Path.Combine(Root(AppContext.BaseDirectory), "tests", "Apps", "Fontless", "Fontless.csproj"), "-c", "Release", "-o", app, "-nologo", "--disable-build-servers");
        Assert.True(published.Exit == 0, published.Output);
        return app;
    }

    private static async Task<string> NoFontsAsync(string work)
    {
        var file = Path.Combine(work, "no-fonts.conf");
        await File.WriteAllTextAsync(file, $"<?xml version=\"1.0\"?><fontconfig><cachedir>{Path.Combine(work, "fontconfig")}</cachedir></fontconfig>", TestContext.Current.CancellationToken);
        return file;
    }
}
