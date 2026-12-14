using System.Text;
using System.Text.Json;
using Aioros.Development;
using Aioros.Events;
using Aioros.Pages;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Development;

public static class DevelopmentChannel
{
    public const string Path = "/_aioros/dev";

    private static ReadOnlyMemory<byte> Reconnect { get; } = "retry: 250\n\n"u8.ToArray();

    public static Task StreamAsync(HttpContext http, IEventBus bus) => StreamAsync(http, bus, new HashSet<string>());

    /// <summary>Streams the development events, each reload saying whether its source composes one of the pages (<paramref name="composed"/>).</summary>
    public static async Task StreamAsync(HttpContext http, IEventBus bus, IReadOnlySet<string> composed)
    {
        ArgumentNullException.ThrowIfNull(http);
        http.Response.ContentType = "text/event-stream";
        http.Response.Headers.CacheControl = "no-cache";
        using var ended = Live.LiveUpdates.Ended(http);
        var events = bus.SubscribeAsync<object>(ended.Token);
        try
        {
            await http.Response.BodyWriter.WriteAsync(Reconnect, ended.Token);
            await foreach (var message in events)
            {
                if (Format(message, composed) is not { } text)
                {
                    continue;
                }

                await http.Response.BodyWriter.WriteAsync(Encoding.UTF8.GetBytes(text), ended.Token);
                await http.Response.BodyWriter.FlushAsync(ended.Token);
            }
        }
        catch (OperationCanceledException) when (ended.IsCancellationRequested)
        {
            return;
        }
    }

    /// <summary>Applies the development events to the plans until <paramref name="cancellationToken"/> stops it, which ends it as completed: stopping the host is a normal exit.</summary>
    public static async Task InvalidateAsync(IEventBus bus, PlanCache cache, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        try
        {
            await foreach (var message in bus.SubscribeAsync<object>(cancellationToken))
            {
                Apply(message, cache);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    public static void Apply(object message, PlanCache cache)
    {
        if (message is XamlReloaded)
        {
            cache.Reload();
        }
        else if (message is CodeReloaded)
        {
            cache.Clear();
        }
    }

    /// <summary>The sources the pages are composed from: their layouts' and their own XAML.</summary>
    public static IReadOnlySet<string> Composed(IEnumerable<PageDefinition> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        return pages.SelectMany(page => page.Sources).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The event for the message, a reload saying whether its source composes pages (<paramref name="composed"/>).</summary>
    public static string? Format(object message, IReadOnlySet<string> composed)
    {
        ArgumentNullException.ThrowIfNull(composed);
        return message is XamlReloaded reloaded
            ? $"event: reload\ndata: {JsonSerializer.Serialize(new Reload(reloaded.Source, composed.Contains(reloaded.Source)), FailureContext.Default.Reload)}\n\n"
            : Format(message);
    }

    public static string? Format(object message) => message switch
    {
        XamlReloaded reloaded => $"event: reload\ndata: {reloaded.Source}\n\n",
        CodeReloaded => "event: reload\ndata: code\n\n",
        BuildReported build => $"event: build\ndata: {JsonSerializer.Serialize(build, BuildContext.Default.BuildReported)}\n\n",
        XamlReloadFailed failed => $"event: failure\ndata: {JsonSerializer.Serialize(new Failure(failed.Source, failed.Message, failed.Line, failed.Column), FailureContext.Default.Failure)}\n\n",
        _ => null,
    };
}

public sealed record Failure(string Source, string Message, int? Line = null, int? Column = null);

/// <summary>A reloaded source, and whether a page is composed from it, so only the pages it composes refetch.</summary>
public sealed record Reload(string Source, bool Scoped);

[System.Text.Json.Serialization.JsonSourceGenerationOptions(PropertyNamingPolicy = System.Text.Json.Serialization.JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
[System.Text.Json.Serialization.JsonSerializable(typeof(Failure))]
[System.Text.Json.Serialization.JsonSerializable(typeof(Reload))]
public sealed partial class FailureContext : System.Text.Json.Serialization.JsonSerializerContext;
