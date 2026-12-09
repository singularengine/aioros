using System.Collections.Immutable;

namespace Aioros.Mcp.Editing;

/// <summary>
/// The edits pushed and not yet committed, by source: the file's text when the draft started, the last pushed text, the
/// version shown (the count of pushes the app applied) and the last push's error. One book per server, swapped whole with
/// <see cref="ImmutableInterlocked"/>, so concurrent tool calls never see half an update.
/// </summary>
public sealed class DraftBook
{
    private ImmutableDictionary<string, Draft> _drafts = ImmutableDictionary.Create<string, Draft>(StringComparer.Ordinal);

    public Draft? Of(string source) => _drafts.GetValueOrDefault(source);

    public Draft Pushed(string source, string fileText, string text, DraftError? error) =>
        ImmutableInterlocked.AddOrUpdate(
            ref _drafts,
            source,
            _ => new Draft(fileText, text, error is null ? 1 : 0, error),
            (_, draft) => draft with { Text = text, Shown = error is null ? draft.Shown + 1 : draft.Shown, Error = error });

    public Draft? Remove(string source) => ImmutableInterlocked.TryRemove(ref _drafts, source, out var draft) ? draft : null;
}

/// <summary>A source's draft: the file's text it started from, its text, the version shown and its error.</summary>
public sealed record Draft(string Base, string Text, int Shown, DraftError? Error);

/// <summary>Why a pushed text could not be shown, and where.</summary>
public sealed record DraftError(string Message, int? Line, int? Column);
