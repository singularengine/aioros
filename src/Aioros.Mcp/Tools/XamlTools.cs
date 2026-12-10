using System.ComponentModel;
using System.Text.Json.Nodes;
using Aioros.Mcp.Editing;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Aioros.Mcp.Tools;

/// <summary>An exact text an edit replaces, and its replacement.</summary>
public sealed record XamlEdit([property: Description("The exact text to replace; it must occur once")] string Old, [property: Description("The text put in its place")] string New);

/// <summary>The XAML tools: push a draft, patch it, read it, commit it and revert it, as Studio's and Kensho's agents edit.</summary>
[McpServerToolType]
public sealed class XamlTools(McpApp app, Designer designer)
{
    [McpServerTool(Name = "xaml_push", Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Shows a source's XAML in the running app without saving it. Answers its version, whether it applied, its error with line and column, and the preview's frame.")]
    public Task<CallToolResult> PushAsync(
        [Description("The source, relative to the app's folder: Pages/inbox/Page.axaml")] string source,
        [Description("The whole XAML text")] string xaml,
        [Description("'web' (the default) answers the preview's frame; 'none' answers no image")] string frames = "web",
        CancellationToken cancellationToken = default) =>
        designer.PushAsync(source, xaml, frames, null, cancellationToken);

    [McpServerTool(Name = "xaml_patch", Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Replaces exact texts in the source's draft (or its file when it has none) and pushes the result as xaml_push does. Each old text must occur exactly once.")]
    public async Task<CallToolResult> PatchAsync(
        [Description("The source, relative to the app's folder")] string source,
        [Description("The replacements, applied in order")] XamlEdit[] edits,
        [Description("'web' (the default) answers the preview's frame; 'none' answers no image")] string frames = "web",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(edits);
        source = Sources.Normalize(source);
        var (file, refusal) = await designer.LocateAsync(source, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var text = designer.Drafts.Of(source)?.Text ?? (File.Exists(file) ? await File.ReadAllTextAsync(file, cancellationToken) : null);
        if (text is null)
        {
            return Answers.Refused("unknown-source", $"'{source}' does not exist.");
        }

        for (var index = 0; index < edits.Length; index++)
        {
            var occurrences = Occurrences(text, edits[index].Old);
            if (occurrences != 1)
            {
                return Answers.Refused("patch-mismatch", $"Edit {index} occurs {occurrences} times in '{source}'; it must occur once. Nothing was pushed.", new JsonObject { ["edit"] = index, ["occurrences"] = occurrences });
            }

            text = text.Replace(edits[index].Old, edits[index].New, StringComparison.Ordinal);
        }

        return await designer.PushAsync(source, text, frames, answer =>
        {
            answer["edits"] = new JsonArray([.. edits.Select(static _ => (JsonNode)new JsonObject { ["applied"] = true })]);
            return answer;
        }, cancellationToken);
    }

    [McpServerTool(Name = "xaml_get", ReadOnly = true, OpenWorld = false)]
    [Description("Reads a source: its file on disk, its draft, the version shown, the draft's error, and its kind (page, layout, view, app, component or other).")]
    public async Task<CallToolResult> GetAsync([Description("The source, relative to the app's folder")] string source, CancellationToken cancellationToken = default)
    {
        source = Sources.Normalize(source);
        if (await Sources.FileOfAsync(app, source, cancellationToken) is not { } file)
        {
            return Answers.Refused("outside-project", $"'{source}' is outside the app's folder and the projects it references.");
        }

        var draft = designer.Drafts.Of(source);
        if (draft is null && !File.Exists(file))
        {
            return Answers.Refused("unknown-source", $"'{source}' does not exist.");
        }

        return Answers.Ok(new JsonObject
        {
            ["file"] = File.Exists(file) ? await File.ReadAllTextAsync(file, cancellationToken) : null,
            ["draft"] = draft?.Text,
            ["shownVersion"] = draft?.Shown ?? 0,
            ["error"] = Designer.Json(draft?.Error),
            ["kind"] = Sources.KindOf(source),
        });
    }

    [McpServerTool(Name = "xaml_commit", Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Writes the source's draft to disk, only when the file still holds the text the draft started from; otherwise answers disk-changed with both texts.")]
    public async Task<CallToolResult> CommitAsync([Description("The source, relative to the app's folder")] string source, CancellationToken cancellationToken = default)
    {
        source = Sources.Normalize(source);
        var (file, refusal) = await designer.LocateAsync(source, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        if (designer.Drafts.Of(source) is not { } draft)
        {
            return Answers.Refused("no-draft", $"'{source}' has no draft to commit.");
        }

        if (draft.Error is not null)
        {
            return Answers.Refused("xaml-invalid", $"The draft of '{source}' could not be shown: {draft.Error.Message}", new JsonObject { ["xamlError"] = Designer.Json(draft.Error) });
        }

        var disk = File.Exists(file) ? await File.ReadAllTextAsync(file, cancellationToken) : string.Empty;
        if (!string.Equals(disk, draft.Base, StringComparison.Ordinal))
        {
            return Answers.Refused("disk-changed", $"'{source}' changed on disk since its draft started; nothing was written.", new JsonObject { ["disk"] = disk, ["draftBase"] = draft.Base });
        }

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllTextAsync(file!, draft.Text, cancellationToken);
        designer.Drafts.Remove(source);
        return Answers.Ok(new JsonObject { ["written"] = source, ["version"] = draft.Shown });
    }

    [McpServerTool(Name = "xaml_revert", Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Drops the source's draft and shows its file on disk again.")]
    public Task<CallToolResult> RevertAsync(
        [Description("The source, relative to the app's folder")] string source,
        [Description("'web' (the default) answers the preview's frame; 'none' answers no image")] string frames = "web",
        CancellationToken cancellationToken = default) =>
        designer.RevertAsync(source, frames, cancellationToken);

    private static int Occurrences(string text, string old)
    {
        if (old.Length == 0)
        {
            return 0;
        }

        var count = 0;
        for (var at = text.IndexOf(old, StringComparison.Ordinal); at >= 0; at = text.IndexOf(old, at + old.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
