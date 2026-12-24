using Aioros.Hosting;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Functions;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;
using Aioros.Targets.Ssr.Updates;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Microsoft.AspNetCore.Builder;

public static class AiorosEndpoints
{
    /// <summary>Maps the app's pages and server functions on the web; the desktop app shows its pages itself.</summary>
    /// <param name="app">The app.</param>
    /// <param name="pages">
    /// Who may open pages that no loader protects, as Razor Pages conventions:
    /// <c>pages =&gt; pages.AuthorizeFolder("/account").AllowAnonymousToPage("/account/login")</c>.
    /// </param>
    /// <param name="notFound">Whether paths no endpoint matches get the not-found page; false leaves them to the app's own fallback.</param>
    public static WebApplication MapAioros(this WebApplication app, Action<PageConventions>? pages = null, bool notFound = true)
    {
        ArgumentNullException.ThrowIfNull(app);
        var mode = app.Services.GetService<AiorosMode>() ?? throw AiorosHost.Missing<AiorosMode>();
        if (mode.Role != AiorosRole.Client)
        {
            app.Services.GetRequiredService<AiorosApp>().ServerPipeline?.Invoke(app);
        }

        if (mode.Desktop)
        {
            return app;
        }

        app.UseResponseCompression();
        app.UseAiorosPathBase();
        if (!app.Environment.IsDevelopment())
        {
            app.UseWhen(Framework, branch => branch.UseExceptionHandler(errors => errors.Run(ErrorAsync)));
        }

        if (Directory.Exists(app.Environment.WebRootPath))
        {
            app.UseStaticFiles();
        }

        app.UseUpdateFeed(app.Configuration[UpdateFeed.FolderSetting]);
        MapFramework(app, pages, notFound);
        return app;
    }

    /// <summary>Maps the framework's endpoints in a group whose metadata marks them as the framework's (<see cref="Framework"/>).</summary>
    private static void MapFramework(WebApplication app, Action<PageConventions>? pages, bool notFound)
    {
        var aioros = app.Services.GetRequiredService<AiorosApp>();
        var framework = app.MapGroup(string.Empty).WithMetadata(FrameworkEndpoint.Instance);
        framework.MapServerFunctions(aioros.Functions);
        foreach (var feature in app.Services.GetServices<FeatureEndpoints>())
        {
            feature.Map(app, framework, aioros);
        }
        var conventions = new PageConventions();
        pages?.Invoke(conventions);
        framework.MapAiorosPages(aioros.Pages, conventions, notFound);
        framework.MapGet(AiorosHost.FontsPath + "/{name}", FontAsync);
        framework.MapGet(AiorosHost.FontsPath + "/r/{assembly}/{**path}", ResourceFontAsync);
        framework.MapMethods(AiorosHost.ImagesPath + "/{fingerprint}/{assembly}/{**path}", [HttpMethods.Get, HttpMethods.Head], ImageAsync);
    }

    /// <summary>
    /// Whether a request is the framework's: its endpoint is one <see cref="MapAioros"/> mapped, or it matched none. The
    /// error page answers only those, so a host's own endpoints keep the host's error handling.
    /// </summary>
    private static bool Framework(HttpContext http) => http.GetEndpoint() is not { } endpoint || endpoint.Metadata.GetMetadata<FrameworkEndpoint>() is not null;

    public static int RunAioros(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var mode = app.Services.GetRequiredService<AiorosMode>();
        if (!mode.Desktop)
        {
            app.Run();
            return Environment.ExitCode;
        }

        return AvaloniaEngine.RunDesktop(app, app.Services.GetRequiredService<AiorosApp>(), mode);
    }

    /// <summary>The metadata of the endpoints <see cref="MapAioros"/> maps.</summary>
    private sealed class FrameworkEndpoint
    {
        public static readonly FrameworkEndpoint Instance = new();
    }

    private static Task ErrorAsync(HttpContext http) => http.RequestServices.GetRequiredService<PageHandler>().ErrorAsync(http);

    private static async Task<IResult> ResourceFontAsync(string assembly, string path, HttpContext http)
    {
        var font = await AvaloniaEngine.ReadFontAsync(assembly, path, http.RequestAborted);
        if (font is null)
        {
            return Results.NotFound();
        }

        http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return Results.Bytes(font, path.EndsWith(".otf", StringComparison.OrdinalIgnoreCase) ? "font/otf" : "font/ttf");
    }

    /// <summary>
    /// An image of the app's resources under the fingerprint of its bytes, cached for a year (<c>immutable</c>) with the
    /// fingerprint as its entity tag, as Next.js serves <c>/_next/static/media</c> and Blazor's <c>MapStaticAssets</c> serves
    /// fingerprinted files; another fingerprint names a content the app no longer has and is not found. Its query names the
    /// variant an image brush draws (<c>o</c> its opacity, <c>f</c> its flipped tile), served as a PNG under its own tag, as
    /// Next.js's image optimizer serves the width and quality its query names; any other query is not found.
    /// </summary>
    private static async Task<IResult> ImageAsync(string fingerprint, string assembly, string path, HttpContext http)
    {
        var (opacity, flip) = ((string?)http.Request.Query["o"], (string?)http.Request.Query["f"]);
        var canonical = opacity is null && flip is null ? string.Empty : "?" + string.Join('&', new[] { opacity is null ? null : "o=" + opacity, flip is null ? null : "f=" + flip }.OfType<string>());
        if (!string.Equals(http.Request.QueryString.Value ?? string.Empty, canonical, StringComparison.Ordinal)
            || await AvaloniaEngine.ReadImageAsync(fingerprint, assembly, path, opacity, flip, http.RequestAborted) is not { } image)
        {
            return Results.NotFound();
        }

        http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        var tag = string.Join('-', new[] { fingerprint, opacity is null ? null : "o" + opacity, flip is null ? null : "f" + flip }.OfType<string>());
        return Results.Bytes(image.Bytes, image.ContentType, entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue("\"" + tag + "\""));
    }

    private static async Task<IResult> FontAsync(string name, HttpContext http)
    {
        var font = await WebFonts.ReadAsync(name, http.RequestAborted);
        if (font is null)
        {
            return Results.NotFound();
        }

        http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return Results.Bytes(font, "font/woff2");
    }
}
