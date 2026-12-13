using System.Text.Json;
using Aioros.DevTools.Protocol;

namespace Aioros.DevTools.Pages;

/// <summary>
/// The targets Chromium attaches while they wait to start: those a restricted page started (its out-of-process iframes
/// and dedicated workers, the popups it opened, the service and shared workers of its browser context) keep the page's allowed origins, with
/// <c>Fetch</c> enabled on their session before they run, and one whose <c>Fetch</c> cannot be enabled is closed, never resumed;
/// a dedicated worker has no <c>Fetch</c> of its own, since Chromium pauses its requests on the session of the frame that
/// started it, which is restricted already; any other target waiting to start is resumed, and detached once it runs, since Chromium does not resume a target detached first. A
/// target attached without waiting, such as one this connection attached itself, is left as it is.
/// </summary>
internal static class StartedTargets
{
    public static void Attached(DevToolsConnection connection, DevToolsPage? parent, ReadOnlySpan<byte> parameters)
    {
        using var attached = JsonDocument.Parse(parameters.ToArray());
        var root = attached.RootElement;
        var session = root.GetProperty("sessionId").GetString()!;
        var info = root.GetProperty("targetInfo");
        var type = info.GetProperty("type").GetString();
        var target = info.GetProperty("targetId").GetString();
        var context = info.TryGetProperty("browserContextId", out var named) ? named.GetString() : null;
        var owner = parent?.Owner ?? type switch
        {
            "page" => info.TryGetProperty("openerId", out var opener) ? connection.PageOfTarget(opener.GetString())?.Owner : null,
            "service_worker" or "shared_worker" => connection.RestrictedIn(context),
            _ => null,
        };
        if (owner is { Restricted: true } && type is "page" or "iframe" or "worker" or "service_worker" or "shared_worker")
        {
            _ = RestrictAsync(connection, connection.Attach(session, owner, target, context), type);
            return;
        }

        if (root.TryGetProperty("waitingForDebugger"u8, out var waiting) && waiting.GetBoolean())
        {
            _ = ResumeAsync(connection, connection.Attach(session), parent?.Session);
        }
    }

    private static async Task RestrictAsync(DevToolsConnection connection, DevToolsPage child, string? type)
    {
        try
        {
            if (type is not "worker")
            {
                await child.SendAsync("Fetch.enable", DevToolsPage.FetchEverything, CancellationToken.None);
            }
        }
        catch (DevToolsException)
        {
            connection.Post((string?)null, "Target.closeTarget", json => json.WriteString("targetId"u8, child.Target));
            return;
        }

        if (type is "page" or "iframe")
        {
            connection.Post(child.Session, "Target.setAutoAttach", DevToolsPage.AutoAttach);
        }

        connection.Post(child.Session, "Runtime.runIfWaitingForDebugger", null);
    }

    private static async Task ResumeAsync(DevToolsConnection connection, DevToolsPage started, string? parent)
    {
        try
        {
            await started.SendAsync("Runtime.runIfWaitingForDebugger", null, CancellationToken.None);
        }
        catch (DevToolsException)
        {
            return;
        }

        connection.Post(parent, "Target.detachFromTarget", json => json.WriteString("sessionId"u8, started.Session));
    }
}
