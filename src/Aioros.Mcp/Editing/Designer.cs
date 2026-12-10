using System.Diagnostics;
using System.Text.Json.Nodes;
using Aioros.Mcp.Preview;
using Aioros.Mcp.Tools;
using ModelContextProtocol.Protocol;

namespace Aioros.Mcp.Editing;

/// <summary>
/// Shows drafts in the running app: pushes a source's text to <c>/_aioros/design/xaml</c>, keeps it in the
/// <see cref="DraftBook"/>, and answers its version, error, time and frame per target: <c>web</c>, the browser's capture of
/// the preview's path when a browser is found, the engine's otherwise; and <c>native</c> while the app's native renderer runs.
/// </summary>
public sealed class Designer(McpApp app, AppClient client, DraftBook drafts, PreviewPath path, IWebFrames browser, INativePreview? native = null)
{
    public const string NoFrames = "none";

    public DraftBook Drafts => drafts;

    /// <summary>The source's file and text, or the refusal: <c>outside-project</c>, or <c>unknown-source</c> for a file that is not XAML.</summary>
    public async Task<(string? File, CallToolResult? Refusal)> LocateAsync(string source, CancellationToken cancellationToken)
    {
        if (await Sources.PathOfAsync(app, source, cancellationToken) is not { } file)
        {
            return (null, Answers.Refused("outside-project", $"'{source}' is outside the app's folder {app.Root} and the projects it references."));
        }

        return source.EndsWith(".axaml", StringComparison.Ordinal)
            ? (file, null)
            : (null, Answers.Refused("unknown-source", $"'{source}' is not a XAML source (.axaml)."));
    }

    public async Task<CallToolResult> PushAsync(string source, string xaml, string frames, Func<JsonObject, JsonObject>? more, CancellationToken cancellationToken)
    {
        source = Sources.Normalize(source);
        var (file, refusal) = await LocateAsync(source, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var fileText = File.Exists(file) ? await File.ReadAllTextAsync(file, cancellationToken) : string.Empty;
        var started = Stopwatch.GetTimestamp();
        var answer = await client.PostAsync(AppClient.Design + "/xaml", new JsonObject { ["source"] = source, ["xaml"] = xaml }, cancellationToken);
        if (Refusal(answer, source) is { } refused)
        {
            return refused;
        }

        var error = Error(answer.Json!["error"]);
        var draft = drafts.Pushed(source, fileText, xaml, error);
        return await ShownAsync(source, xaml, draft.Shown, answer.Json, Stopwatch.GetElapsedTime(started), frames, more, cancellationToken);
    }

    public async Task<CallToolResult> RevertAsync(string source, string frames, CancellationToken cancellationToken)
    {
        source = Sources.Normalize(source);
        var (file, refusal) = await LocateAsync(source, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        if (drafts.Remove(source) is null)
        {
            return Answers.Refused("no-draft", $"'{source}' has no draft to revert.");
        }

        var started = Stopwatch.GetTimestamp();
        var answer = await client.PostAsync(AppClient.Design + "/revert", new JsonObject { ["source"] = source }, cancellationToken);
        var saved = File.Exists(file) ? await File.ReadAllTextAsync(file, cancellationToken) : string.Empty;
        return Refusal(answer, source) ?? await ShownAsync(source, saved, 0, answer.Json!, Stopwatch.GetElapsedTime(started), frames, null, cancellationToken);
    }

    /// <summary>The refusal an answer of the app makes: not running, or its code.</summary>
    public static CallToolResult? Refusal(AppAnswer answer, string subject)
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (!answer.Running)
        {
            return NotRunning(answer);
        }

        return answer.Code switch
        {
            "not-live-yet" => Answers.Refused("not-live-yet", $"'{subject}' is not shown live yet: only pages, layouts, views placed in pages and App.axaml are; commit it and the app rebuilds."),
            "outside-project" => Answers.Refused("outside-project", $"'{subject}' is outside the app's folder."),
            "unknown-source" => Answers.Refused("unknown-source", $"'{subject}' does not exist."),
            "unknown-route" => Answers.Refused("unknown-route", $"No page answers '{subject}'."),
            "sign-in-required" or "forbidden" => SignIn(answer.Code, subject),
            _ when answer.Status is >= 200 and < 300 && answer.Json is not null => null,
            _ when answer.Status == 404 => Answers.Refused("unknown-route", $"No page answers '{subject}'."),
            _ => Answers.Refused("app-error", $"The app answered {answer.Status} for '{subject}'."),
        };
    }

    /// <summary>A page whose loader refused the tool's user: why, and how to check and render it as a user its rules accept.</summary>
    public static CallToolResult SignIn(string code, string subject) => Answers.Refused(
        code,
        code == "forbidden"
            ? $"'{subject}' refuses the design user. Restart aioros mcp with --user and --roles its access rules accept to check and render it."
            : $"'{subject}' needs a signed-in user. Restart aioros mcp with --user and --roles its access rules accept to check and render it as that user.");

    public static CallToolResult NotRunning(AppAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        return Answers.Refused("not-running", "The app is not running: it could not be built or started.", new JsonObject { ["output"] = answer.Output ?? string.Empty });
    }

    private static DraftError? Error(JsonNode? error) => error is JsonObject value
        ? new DraftError(value["message"]?.GetValue<string>() ?? string.Empty, value["line"]?.GetValue<int>(), value["column"]?.GetValue<int>())
        : null;

    public static JsonNode? Json(DraftError? error) => error is null
        ? null
        : new JsonObject { ["message"] = error.Message, ["line"] = error.Line, ["column"] = error.Column };

    private async Task<(byte[]? Png, string By)> FrameAsync(CancellationToken cancellationToken)
    {
        if (client.Address is { } address && await browser.CaptureAsync(address, path.Current, new Frame(), cancellationToken) is { Length: > 0 } seen)
        {
            return (seen, "browser");
        }

        var frame = await client.CaptureAsync(path.Current, new Frame(), texts: false, cancellationToken);
        return (frame is { Status: 200, Bytes: { Length: > 0 } png } ? png : null, "engine");
    }

    private async Task<CallToolResult> ShownAsync(string source, string xaml, int version, JsonObject shown, TimeSpan took, string frames, Func<JsonObject, JsonObject>? more, CancellationToken cancellationToken)
    {
        var applied = shown["applied"]?.GetValue<bool>() ?? false;
        var web = new JsonObject { ["shown"] = applied, ["tookMs"] = Math.Round(took.TotalMilliseconds, 1) };
        var images = new List<ContentBlock>();
        var framed = !string.Equals(frames, NoFrames, StringComparison.OrdinalIgnoreCase);
        if (framed)
        {
            var (png, by) = await FrameAsync(cancellationToken);
            if (png is { Length: > 0 })
            {
                web["imageIndex"] = 1;
                web["by"] = by;
                images.Add(Answers.Png(png));
            }
        }

        var targets = new JsonObject { ["web"] = web };
        if (native is { Running: true })
        {
            targets["native"] = await NativeAsync(source, xaml, framed, images, cancellationToken);
        }

        var answer = new JsonObject
        {
            ["source"] = source,
            ["version"] = version,
            ["applied"] = applied,
            ["error"] = shown["error"]?.DeepClone(),
            ["restyled"] = shown["restyled"]?.GetValue<bool>() ?? false,
            ["targets"] = targets,
        };
        return Answers.Ok(more?.Invoke(answer) ?? answer, images);
    }

    private async Task<JsonObject> NativeAsync(string source, string xaml, bool framed, List<ContentBlock> images, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var shown = await native!.ShowAsync(source, xaml, path.Current, framed, cancellationToken);
        var target = new JsonObject { ["shown"] = shown.Error is null, ["tookMs"] = Math.Round(Stopwatch.GetElapsedTime(started).TotalMilliseconds, 1) };
        if (shown.Error is not null)
        {
            target["error"] = Json(shown.Error);
        }

        if (shown.Png is { Length: > 0 } png)
        {
            images.Add(Answers.Png(png));
            target["imageIndex"] = images.Count;
        }

        return target;
    }
}

/// <summary>The path the preview shows, where a push's frame is taken.</summary>
public sealed class PreviewPath
{
    private string _current = "/";

    public string Current => Volatile.Read(ref _current);

    public void Go(string path) => Volatile.Write(ref _current, path);
}
