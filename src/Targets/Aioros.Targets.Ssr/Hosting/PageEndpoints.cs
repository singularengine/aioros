using System.Collections.Immutable;
using Aioros.Targets.Ssr.Themes;
using Aioros.Events;
using Aioros.Pages;
using Aioros.Targets.Ssr.Data;
using Aioros.Targets.Ssr.Development;
using Aioros.Targets.Ssr.Live;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Hosting;

public static class PageEndpoints
{
    /// <summary>Applies the conventions to the special pages, reporting first each page whose own rules they lift (<see cref="LiftedAccess"/>).</summary>
    private static void ApplyConventions(IServiceProvider services, PageConventions? conventions, IEnumerable<PageDefinition> pages, SsrOptions? options)
    {
        if (conventions is null)
        {
            return;
        }

        if (services.GetService<ILoggerFactory>() is { } logs)
        {
            LiftedAccess.Report(logs.CreateLogger(LiftedAccess.Category), conventions, pages, new[] { options?.NotFound, options?.Error, options?.NativeOnly }.OfType<PageDefinition>());
        }

        if (options is not null)
        {
            options.NotFound = conventions.Special(options.NotFound);
            options.Error = conventions.Special(options.Error);
            options.NativeOnly = conventions.Special(options.NativeOnly);
        }
    }

    public static IEndpointRouteBuilder MapAiorosPages(this IEndpointRouteBuilder endpoints, IEnumerable<PageDefinition> pages, PageConventions? conventions = null, bool notFound = true)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var applied = pages.Select(page => conventions?.Apply(page) ?? page).ToList();
        ClientLoaderRefusal.Check(applied);
        SingletonModelRefusal.Check(endpoints.ServiceProvider, applied);
        var options = endpoints.ServiceProvider.GetService<SsrOptions>();
        ApplyConventions(endpoints.ServiceProvider, conventions, pages, options);

        UnreadableAccessRefusal.Check(applied.Concat(new[] { options?.NotFound, options?.Error, options?.NativeOnly }.OfType<PageDefinition>()));
        foreach (var page in applied)
        {
            if (page.NativeOnly)
            {
                Protect(endpoints.MapGet(page.Route, (HttpContext http) => Handler(http).NativeOnlyAsync(http, page)), page);
                continue;
            }

            Protect(StaticFilesFirst.MapGet(endpoints, page.Route, http => Handler(http).GetAsync(http, page)), page);
            Protect(endpoints.MapPost(page.Route, (HttpContext http) => Handler(http).PostAsync(http, page)).DisableAntiforgery(), page);
            if (page.Live)
            {
                Protect(endpoints.MapGet(page.Route.TrimEnd('/') + "/live", (HttpContext http) => LiveUpdates.StreamAsync(http, page, Handler(http))), page);
            }
        }

        endpoints.MapPageData(applied, options?.NotFound);
        endpoints.MapLiveKeys(applied);
        var routed = pages as IReadOnlyCollection<PageDefinition> ?? [.. pages];
        endpoints.MapGet(Search.SearchEndpoints.SitemapPath, (HttpContext http) => Search.SearchEndpoints.SitemapAsync(http, applied));
        endpoints.MapGet(Search.SearchEndpoints.RobotsPath, Search.SearchEndpoints.RobotsAsync);
        endpoints.MapGet(Search.SearchEndpoints.FaviconPath, Search.SearchEndpoints.Favicon);
        endpoints.MapGet(Documents.Stylesheets.Path + "{name}", (HttpContext http, string name) =>
            Documents.Stylesheets.ServeAsync(http, name, http.RequestServices.GetRequiredService<PlanCache>().Styles));
        MapScripts(endpoints);
        MapTemplates(endpoints, applied);
        if (notFound)
        {
            var fallback = endpoints.MapFallback((HttpContext http) => Handler(http).NotFoundAsync(http));
            if (options?.NotFound is { } page)
            {
                Protect(fallback, page);
            }
        }

        endpoints.MapGet("/theme/{name}", (HttpContext http, string name) => ThemeSwitch.Switch(http, name));
        if (endpoints.ServiceProvider.GetRequiredService<SsrOptions>().Development)
        {
            MapDevelopment(endpoints, routed);
        }

        return endpoints;
    }

    private static void MapDevelopment(IEndpointRouteBuilder endpoints, IReadOnlyCollection<PageDefinition> pages)
    {
        var composed = DevelopmentChannel.Composed(pages);
        endpoints.MapGet(DevelopmentChannel.Path, (HttpContext http) => DevelopmentChannel.StreamAsync(http, http.RequestServices.GetRequiredService<IEventBus>(), composed));
        endpoints.MapPost(DevelopmentBuild.Path, (HttpContext http) => DevelopmentBuild.ReceiveAsync(
            http, http.RequestServices.GetRequiredService<IEventBus>(), http.RequestServices.GetRequiredService<SsrOptions>(), http.RequestServices.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>()));
        var all = pages.ToList();
        endpoints.MapGet(CaptureEndpoint.Path, (HttpContext http) => CaptureEndpoint.HandleAsync(
            http, all, http.RequestServices.GetRequiredService<Runtime.Rendering.IPageCapture>(), http.RequestServices.GetRequiredService<SsrOptions>()));
        DesignEndpoints.Map(endpoints, all);
    }

    private static void Protect(IEndpointConventionBuilder endpoint, PageDefinition page)
    {
        if (!page.Access.IsEmpty)
        {
            endpoint.RequireAuthorization([.. page.Access.Select(static access => Access.AccessRules.Authorize(access.Policy, access.Roles, access.AuthenticationSchemes))]);
        }
    }

    /// <summary>
    /// The plans' templates, each answered under the access rules of the pages it belongs to: the routed pages and the
    /// special ones (not found, error, the native-only stand-in), whose plans are cached under their own routes.
    /// </summary>
    private static void MapTemplates(IEndpointRouteBuilder endpoints, List<PageDefinition> pages)
    {
        var options = endpoints.ServiceProvider.GetService<SsrOptions>();
        PageDefinition?[] special = [options?.NotFound, options?.Error, options?.NativeOnly];
        var access = pages.Where(page => !page.NativeOnly).Concat(special.OfType<PageDefinition>()).GroupBy(page => page.Route, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.SelectMany(page => page.Access).ToImmutableArray(), StringComparer.Ordinal);
        var instant = pages.Where(page => !page.ViewCommands.IsEmpty).GroupBy(page => page.Route, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.SelectMany(page => page.ViewCommands).ToImmutableArray(), StringComparer.Ordinal);
        endpoints.MapGet(PageHandler.TemplatePath + "{fingerprint}", (HttpContext http, string fingerprint) =>
            PlanTemplates.AnswerAsync(http, http.RequestServices.GetRequiredService<PlanCache>(), fingerprint, access, instant));
    }

    private static PageHandler Handler(HttpContext http) => http.RequestServices.GetRequiredService<PageHandler>();

    /// <summary>The framework's script and the modules some pages load, each served under its hash.</summary>
    private static void MapScripts(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Documents.Scripts.Prefix + "{name}", Documents.Scripts.ServeAsync);
        endpoints.MapGet(Documents.OpenInAppScript.Prefix + "{name}", Documents.OpenInAppScript.ServeAsync);
        endpoints.MapGet(Documents.DraftScript.Prefix + "{name}", Documents.DraftScript.ServeAsync);
        endpoints.MapGet(Documents.MorphScript.Prefix + "{name}", Documents.MorphScript.ServeAsync);
        endpoints.MapGet(Documents.PointerScript.Prefix + "{name}", Documents.PointerScript.ServeAsync);
        endpoints.MapGet(Documents.KeyboardScript.Prefix + "{name}", Documents.KeyboardScript.ServeAsync);
        endpoints.MapGet(Documents.OverlayScript.Prefix + "{name}", Documents.OverlayScript.ServeAsync);
        endpoints.MapGet(Documents.SplitScript.Prefix + "{name}", Documents.SplitScript.ServeAsync);
        endpoints.MapGet(Documents.CarouselScript.Prefix + "{name}", Documents.CarouselScript.ServeAsync);
        endpoints.MapGet(Documents.SwipeScript.Prefix + "{name}", Documents.SwipeScript.ServeAsync);
        endpoints.MapGet(Documents.FilterScript.Prefix + "{name}", Documents.FilterScript.ServeAsync);
        endpoints.MapGet(Documents.FlagScript.Prefix + "{name}", Documents.FlagScript.ServeAsync);
        endpoints.MapGet(Documents.ScrollScript.Prefix + "{name}", Documents.ScrollScript.ServeAsync);
        endpoints.MapGet(Documents.CopyScript.Prefix + "{name}", Documents.CopyScript.ServeAsync);
        endpoints.MapGet(Documents.RevealScript.Prefix + "{name}", Documents.RevealScript.ServeAsync);
        endpoints.MapGet(Documents.TransitionScript.Prefix + "{name}", Documents.TransitionScript.ServeAsync);
        endpoints.MapGet(Documents.AnswerScript.Prefix + "{name}", Documents.AnswerScript.ServeAsync);
        endpoints.MapGet(Documents.ModalScript.Prefix + "{name}", Documents.ModalScript.ServeAsync);
        endpoints.MapGet(Documents.ChoiceScript.Prefix + "{name}", Documents.ChoiceScript.ServeAsync);
        endpoints.MapGet(Documents.RangeScript.Prefix + "{name}", Documents.RangeScript.ServeAsync);
        endpoints.MapGet(Documents.ScrollerScript.Prefix + "{name}", Documents.ScrollerScript.ServeAsync);
        endpoints.MapGet(Documents.FitScript.Prefix + "{name}", Documents.FitScript.ServeAsync);
        endpoints.MapGet(Documents.ShareScript.Prefix + "{name}", Documents.ShareScript.ServeAsync);
        endpoints.MapGet(Documents.TileScript.Prefix + "{name}", Documents.TileScript.ServeAsync);
        endpoints.MapGet(Documents.SortScript.Prefix + "{name}", Documents.SortScript.ServeAsync);
        endpoints.MapGet(Documents.GridScript.Prefix + "{name}", Documents.GridScript.ServeAsync);
        endpoints.MapGet(Documents.EventScript.Prefix + "{name}", Documents.EventScript.ServeAsync);
    }
}
