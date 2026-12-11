using System.Collections.Immutable;
using System.Text.Json;
using Aioros.Pages;
using Aioros.Routing.Tables;
using Aioros.Runtime.Design;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Development;

/// <summary>
/// The endpoints a design tool drives the app with in development (an agent's MCP server, a visual editor), answered only to
/// the tool that started the app (<see cref="ToolRequests"/>): show a source's text without saving it, show its file again,
/// the routes, one route's plan checked with its posts verified, and the pages and requests the engine answers instead of a
/// plan. Next.js's dev server answers its MCP tools the same way, from the running app.
/// </summary>
public static class DesignEndpoints
{
    public const string Prefix = "/_aioros/design";

    public const string XamlPath = Prefix + "/xaml";

    public const string RevertPath = Prefix + "/revert";

    public const string RoutesPath = Prefix + "/routes";

    public const string CheckPath = Prefix + "/check";

    public const string EnginePagesPath = Prefix + "/engine-pages";

    internal static void Map(IEndpointRouteBuilder endpoints, IReadOnlyList<PageDefinition> pages)
    {
        endpoints.MapPost(XamlPath, PushAsync).DisableAntiforgery();
        endpoints.MapPost(RevertPath, RevertAsync).DisableAntiforgery();
        endpoints.MapGet(RoutesPath, (HttpContext http) => RoutesAsync(http, pages));
        endpoints.MapPost(CheckPath, (HttpContext http) => CheckAsync(http, pages)).DisableAntiforgery();
        endpoints.MapGet(EnginePagesPath, (HttpContext http) => EnginePagesAsync(http, pages));
    }

    /// <summary><c>POST /_aioros/design/xaml</c> with <c>{ "source", "xaml" }</c>: shows the text without saving it.</summary>
    public static async Task PushAsync(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        using var body = await BodyAsync(http);
        if (body is null)
        {
            return;
        }

        if (Text(body, "source") is not { } source || Text(body, "xaml") is not { } xaml)
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        await AnswerAsync(http, await Feed(http).ShowAsync(source, xaml, http.RequestAborted));
    }

    /// <summary><c>POST /_aioros/design/revert</c> with <c>{ "source" }</c>: shows the file's text on disk again.</summary>
    public static async Task RevertAsync(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        using var body = await BodyAsync(http);
        if (body is null)
        {
            return;
        }

        if (Text(body, "source") is not { } source)
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        await AnswerAsync(http, await Feed(http).RevertAsync(source, http.RequestAborted));
    }

    /// <summary><c>GET /_aioros/design/routes</c>: every route with what serves it.</summary>
    public static async Task RoutesAsync(HttpContext http, IReadOnlyList<PageDefinition> pages)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(pages);
        if (!Allowed(http))
        {
            return;
        }

        await WriteAsync(http, StatusCodes.Status200OK, json =>
        {
            json.WriteStartArray("routes");
            foreach (var page in pages)
            {
                json.WriteStartObject();
                json.WriteString("route", page.Route);
                json.WriteString("source", page.Source);
                Strings(json, "layouts", page.Layouts.Select(static layout => layout.Source));
                Strings(json, "views", page.Views.Select(static view => view.View.Source));
                json.WriteBoolean("loader", page.Loader is not null);
                Strings(json, "platforms", Platforms(page.Platforms));
                json.WriteBoolean("live", page.Live);
                json.WriteStartArray("access");
                foreach (var access in page.Access)
                {
                    json.WriteStartObject();
                    json.WriteString("policy", access.Policy);
                    json.WriteString("roles", access.Roles);
                    json.WriteEndObject();
                }

                json.WriteEndArray();
                json.WriteEndObject();
            }

            json.WriteEndArray();
        });
    }

    /// <summary>
    /// <c>POST /_aioros/design/check</c> with <c>{ "route" }</c>: the page's verdict as <c>aioros build</c> computes it, its
    /// posts verified (<see cref="Warmup.CheckAsync"/>); with <c>{ "xaml" }</c> instead, whether the text parses.
    /// </summary>
    public static async Task CheckAsync(HttpContext http, IReadOnlyList<PageDefinition> pages)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(pages);
        using var body = await BodyAsync(http);
        if (body is null)
        {
            return;
        }

        if (Text(body, "route") is { } path)
        {
            await CheckRouteAsync(http, pages, path);
        }
        else if (Text(body, "xaml") is { } xaml)
        {
            var error = await Feed(http).ParseAsync(xaml, http.RequestAborted);
            await WriteAsync(http, StatusCodes.Status200OK, json =>
            {
                json.WriteBoolean("parses", error is null);
                Error(json, error);
            });
        }
        else
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
        }
    }

    /// <summary><c>GET /_aioros/design/engine-pages</c>: the pages the engine answers and why, the posts it answers, and the requests whose plan missed.</summary>
    public static async Task EnginePagesAsync(HttpContext http, IReadOnlyList<PageDefinition> pages)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(pages);
        if (!Allowed(http))
        {
            return;
        }

        var handler = http.RequestServices.GetRequiredService<PageHandler>();
        var outcomes = await Warmup.RunAsync(Warmup.Planned(pages), http.RequestServices, handler, posts: false, verify: true, http.RequestAborted);
        var misses = http.RequestServices.GetService<PlanMissCounter>()?.Misses ?? [];
        await WriteAsync(http, StatusCodes.Status200OK, json =>
        {
            json.WriteStartArray("pages");
            foreach (var outcome in outcomes.Where(static outcome => !outcome.Skipped && (outcome.Reason is not null || outcome.Error is not null)))
            {
                json.WriteStartObject();
                json.WriteString("route", outcome.Route);
                json.WriteString("reason", Failure(outcome));
                Position(json, "at", outcome.At);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("posts");
            foreach (var (route, verdict) in outcomes.SelectMany(static outcome => outcome.Diverging.Select(verdict => (outcome.Route, verdict))))
            {
                json.WriteStartObject();
                json.WriteString("route", route);
                json.WriteString("field", verdict.Field.Name);
                json.WriteString("reason", verdict.Difference);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("misses");
            foreach (var miss in misses)
            {
                json.WriteStartObject();
                json.WriteString("route", miss.Route);
                json.WriteString("answer", miss.Answer);
                json.WriteNumber("count", miss.Count);
                json.WriteString("reason", miss.Reason);
                json.WriteEndObject();
            }

            json.WriteEndArray();
        });
    }

    private static async Task CheckRouteAsync(HttpContext http, IReadOnlyList<PageDefinition> pages, string path)
    {
        var routed = pages.Where(static page => !page.NativeOnly).ToList();
        var match = routed.Aggregate(RouteTable.Empty, static (routes, page) => routes.Add(page.Route)).Match(path);
        if (!match.IsMatch)
        {
            await CodeAsync(http, StatusCodes.Status404NotFound, "unknown-route");
            return;
        }

        var page = routed.First(candidate => candidate.Route == match.Template);
        var request = new PageRequest(path, match.Values.All, ImmutableDictionary<string, string>.Empty) { User = http.User };
        var outcome = await BackgroundWork.RunAsync(() => Warmup.CheckAsync(page, request, http.RequestServices, http.RequestServices.GetRequiredService<PageHandler>(), http.RequestAborted));
        if (DesignUser.Refusal(outcome.Error) is { } refusal)
        {
            await WriteAsync(http, StatusCodes.Status200OK, json =>
            {
                json.WriteStartObject("refused");
                json.WriteString("code", refusal);
                json.WriteString("message", outcome.Error!.Message);
                json.WriteEndObject();
                json.WriteStartObject("plan");
                json.WriteBoolean("reusable", false);
                json.WriteEndObject();
            });
            return;
        }

        var compiled = outcome.Entries.IsDefaultOrEmpty ? null : outcome.Entries[0].Entry.Page;
        await WriteAsync(http, StatusCodes.Status200OK, json =>
        {
            json.WriteBoolean("parses", outcome.Error is null);
            Error(json, outcome.Error is null ? null : new DesignError(outcome.Error.Message, null, null));
            json.WriteStartObject("plan");
            json.WriteBoolean("reusable", outcome.Error is null && outcome.Reason is null && compiled is not null);
            json.WriteString("failure", Failure(outcome));
            Position(json, "at", outcome.At ?? compiled?.FailureAt);
            Strings(json, "warnings", outcome.Warnings);
            json.WriteEndObject();
            json.WriteStartObject("posts");
            json.WriteNumber("verified", outcome.Verified);
            json.WriteStartArray("diverging");
            foreach (var verdict in outcome.Diverging)
            {
                json.WriteStartObject();
                json.WriteString("field", verdict.Field.Name);
                json.WriteString("difference", verdict.Difference);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteNumber("unverified", outcome.Unverified);
            json.WriteStartObject("localInputs");
            Strings(json, "proven", outcome.Proof.Proven);
            json.WriteStartArray("failures");
            foreach (var failure in outcome.Proof.Failures)
            {
                json.WriteStartObject();
                json.WriteString("field", failure.Field);
                json.WriteString("reason", failure.Reason);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
            json.WriteEndObject();
        });
    }

    private static Task AnswerAsync(HttpContext http, DesignShown shown) => shown.Refusal switch
    {
        DesignRefusal.NotLive => CodeAsync(http, StatusCodes.Status422UnprocessableEntity, "not-live-yet"),
        DesignRefusal.OutsideProject => CodeAsync(http, StatusCodes.Status422UnprocessableEntity, "outside-project"),
        DesignRefusal.UnknownSource => CodeAsync(http, StatusCodes.Status404NotFound, "unknown-source"),
        _ => WriteAsync(http, StatusCodes.Status200OK, json =>
        {
            json.WriteBoolean("applied", shown.Applied);
            Error(json, shown.Error);
            json.WriteBoolean("restyled", shown.Restyled);
        }),
    };

    private static string? Failure(WarmupOutcome outcome) =>
        outcome.Reason is { } reason && reason.StartsWith(Warmup.NotReusable, StringComparison.Ordinal) ? reason[Warmup.NotReusable.Length..] : outcome.Reason ?? outcome.Error?.Message;

    private static IDesignFeed Feed(HttpContext http) => http.RequestServices.GetRequiredService<IDesignFeed>();

    private static bool Allowed(HttpContext http)
    {
        if (ToolRequests.FromTool(http, http.RequestServices.GetService<SsrOptions>()?.DevelopmentToken))
        {
            DesignUser.Apply(http);
            return true;
        }

        http.Response.StatusCode = StatusCodes.Status403Forbidden;
        return false;
    }

    private static async Task<JsonDocument?> BodyAsync(HttpContext http)
    {
        if (!Allowed(http))
        {
            return null;
        }

        try
        {
            var body = await JsonDocument.ParseAsync(http.Request.Body, default, http.RequestAborted);
            if (body.RootElement.ValueKind == JsonValueKind.Object)
            {
                return body;
            }

            body.Dispose();
        }
        catch (JsonException)
        {
        }

        http.Response.StatusCode = StatusCodes.Status400BadRequest;
        return null;
    }

    private static string? Text(JsonDocument body, string name) =>
        body.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static IEnumerable<string> Platforms(PagePlatforms platforms)
    {
        if ((platforms & PagePlatforms.Web) != 0)
        {
            yield return "web";
        }

        if ((platforms & PagePlatforms.Desktop) != 0)
        {
            yield return "desktop";
        }
    }

    private static void Strings(Utf8JsonWriter json, string name, IEnumerable<string> values)
    {
        json.WriteStartArray(name);
        foreach (var value in values)
        {
            json.WriteStringValue(value);
        }

        json.WriteEndArray();
    }

    private static void Error(Utf8JsonWriter json, DesignError? error)
    {
        if (error is null)
        {
            json.WriteNull("error");
            return;
        }

        json.WriteStartObject("error");
        json.WriteString("message", error.Message);
        Number(json, "line", error.Line);
        Number(json, "column", error.Column);
        json.WriteEndObject();
    }

    private static void Position(Utf8JsonWriter json, string name, SourcePosition? at)
    {
        if (at is null)
        {
            json.WriteNull(name);
            return;
        }

        json.WriteStartObject(name);
        json.WriteString("source", at.Source);
        json.WriteNumber("line", at.Line);
        json.WriteNumber("column", at.Column);
        json.WriteEndObject();
    }

    private static void Number(Utf8JsonWriter json, string name, int? value)
    {
        if (value is { } number)
        {
            json.WriteNumber(name, number);
        }
        else
        {
            json.WriteNull(name);
        }
    }

    private static Task CodeAsync(HttpContext http, int status, string code) =>
        WriteAsync(http, status, json => json.WriteString("code", code));

    private static async Task WriteAsync(HttpContext http, int status, Action<Utf8JsonWriter> write)
    {
        http.Response.StatusCode = status;
        http.Response.ContentType = "application/json";
        await using var json = new Utf8JsonWriter(http.Response.Body);
        json.WriteStartObject();
        write(json);
        json.WriteEndObject();
        await json.FlushAsync(http.RequestAborted);
    }
}
