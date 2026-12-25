using System.Buffers;
using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Globalization;
using Aioros.Pages;
using Microsoft.Extensions.Logging;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The kept members of the page a post is answered for (<c>a:Web.Keep</c>, <see cref="PageDefinition.Kept"/>), set by the
/// web target for the post: the values the loaders gave its models, restored from the post's sealed <c>_k</c> field
/// before its fields are bound and its command runs, carried onto a model created again after the command, and written
/// back, those that differ from the loaders' values only, by <see cref="KeepNode"/> (decision "Kept page state"). The
/// seal's purpose names the request's path, its visitor and the members, and lives <see cref="KeptScope.Lifetime"/>, so
/// a <c>_k</c> opens only on the page and for the visitor it was written for, and only for a while.
/// </summary>
public sealed partial class KeptStates : IDisposable
{
    /// <summary>The hidden field the kept values travel in.</summary>
    public const string Field = "_k";

    /// <summary>The longest <see cref="Field"/> a post may carry.</summary>
    public const int MaxLength = 65536;

    private static readonly AsyncLocal<KeptStates?> Ambient = new();

    private readonly KeptStates? _outer;
    private readonly ImmutableArray<KeptMember> _members;
    private readonly IStateSeal? _seal;
    private readonly string _purpose;
    private readonly KeptScope _scope;
    private readonly string?[] _loaded;

    private KeptStates(PageDefinition page, ImmutableArray<object?> models, KeptScope scope, IStateSeal? seal)
    {
        _outer = Ambient.Value;
        _members = page.Kept;
        _scope = scope;
        _purpose = Purpose(scope.Path, scope.Visitor, page.Kept) + "\n";
        _seal = seal?.For(_purpose[..^1], scope.Lifetime);
        _loaded = [.. page.Kept.Select(member => Read(member, models))];
        Ambient.Value = this;
    }

    /// <summary>The kept members of the post being answered, or nothing outside one or for a page that keeps none.</summary>
    public static KeptStates? Current => Ambient.Value;

    /// <summary>
    /// Starts keeping the members of <paramref name="page"/> for a post on <see cref="KeptScope.Path"/> by
    /// <see cref="KeptScope.Visitor"/>, with the values the loaders gave <paramref name="models"/>, sealed with the
    /// request's seal (<see cref="StateSeals.Current"/>); nothing for a page that keeps none.
    /// </summary>
    public static KeptStates? Begin(PageDefinition page, ImmutableArray<object?> models, KeptScope scope)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(scope);
        return page.Kept.IsDefaultOrEmpty || models.IsDefault ? null : new KeptStates(page, models, scope, StateSeals.Current);
    }

    /// <summary>The purpose a page's kept values are sealed for: the path they were written on, the visitor they were written for and the page's members.</summary>
    public static string Purpose(string path, string visitor, ImmutableArray<KeptMember> members) =>
        "Aioros.Keep " + path + " " + visitor + " " + string.Join(",", members.Select(static member => member.Slot.ToString(CultureInfo.InvariantCulture) + ":" + member.Path));

    /// <summary>
    /// Restores the post's kept values into <paramref name="models"/>, or returns <see langword="false"/> when its
    /// <see cref="Field"/> is too long, not sealed by this server for this page and visitor, expired, holds a member or a
    /// value the page does not have, or one the model's setter throws for, and whenever there is no seal: a post with no
    /// <see cref="Field"/> restores nothing.
    /// </summary>
    public bool Restore(ImmutableDictionary<string, string> form, ImmutableArray<object?> models)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (!form.TryGetValue(Field, out var posted))
        {
            return true;
        }

        if (posted.Length > MaxLength || Opened(posted) is not { } plain)
        {
            return false;
        }

        var culture = PageCultures.Mark();
        try
        {
            using var document = JsonDocument.Parse(plain, new JsonDocumentOptions { MaxDepth = 2 });
            return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.EnumerateObject().All(kept => Restored(kept, models));
        }
        catch (JsonException)
        {
            return false;
        }
        finally
        {
            PageCultures.NoteSince(culture);
        }
    }

    /// <summary>
    /// Carries the kept values a command left in <paramref name="ran"/> onto the models created again after it,
    /// <paramref name="fresh"/>: those that differ from the loaders' values, whose new values the fresh models' are then.
    /// A model kept across the command (it receives its new data) keeps its values.
    /// </summary>
    public void Carry(ImmutableArray<object?> ran, ImmutableArray<object?> fresh)
    {
        if (ran.IsDefault || fresh.IsDefault)
        {
            return;
        }

        var culture = PageCultures.Mark();
        for (var index = 0; index < _members.Length; index++)
        {
            var member = _members[index];
            if (member.Slot >= ran.Length || member.Slot >= fresh.Length || ReferenceEquals(ran[member.Slot], fresh[member.Slot]))
            {
                continue;
            }

            var left = Read(member, ran);
            var changed = !string.Equals(left, _loaded[index], StringComparison.Ordinal);
            _loaded[index] = Read(member, fresh);
            if (changed && Over(member, left))
            {
                LeftOut(index);
            }
            else if (changed)
            {
                Write(member, fresh, left);
            }
        }

        PageCultures.NoteSince(culture);
    }

    /// <summary>
    /// The sealed text of the kept values of <paramref name="models"/> that differ from the loaders', or nothing when none
    /// does or there is no seal to open it again. A member over <see cref="KeptValues.MaxItems"/> items, or one that would
    /// take the text past <see cref="MaxLength"/>, is left out with a warning, so the next post never carries a state it refuses.
    /// </summary>
    public string? Written(ImmutableArray<object?> models)
    {
        if (models.IsDefault || _seal is not { } seal)
        {
            return null;
        }

        var changed = new List<(int Index, string? Value)>();
        for (var index = 0; index < _members.Length; index++)
        {
            var value = Read(_members[index], models);
            if (string.Equals(value, _loaded[index], StringComparison.Ordinal))
            {
                continue;
            }

            if (Over(_members[index], value))
            {
                LeftOut(index);
                continue;
            }

            changed.Add((index, value));
        }

        while (changed.Count > 0)
        {
            var written = seal.Seal(_purpose + Json(changed));
            if (written.Length <= MaxLength)
            {
                return written;
            }

            var longest = changed.MaxBy(static kept => kept.Value?.Length ?? 0);
            changed.Remove(longest);
            LeftOut(longest.Index);
        }

        return null;
    }

    public void Dispose() => Ambient.Value = _outer;

    private static string Json(List<(int Index, string? Value)> changed)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var (index, value) in changed)
            {
                writer.WriteString(index.ToString(CultureInfo.InvariantCulture), value);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private bool Restored(JsonProperty kept, ImmutableArray<object?> models)
    {
        if (!int.TryParse(kept.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index >= _members.Length
            || kept.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
        {
            return false;
        }

        try
        {
            return Write(_members[index], models, kept.Value.GetString());
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            if (_scope.Log is { } log)
            {
                NotRestored(log, error, _members[index].Path, _scope.Path);
            }

            return false;
        }
    }

    private static bool Over(KeptMember member, string? value) => member.Collection && value is not null && !KeptValues.TrySplit(value, out _);

    private void LeftOut(int index)
    {
        if (_scope.Log is { } log)
        {
            TooLarge(log, _members[index].Path, _scope.Path, KeptValues.MaxItems, MaxLength);
        }
    }

    /// <summary>The kept values a post carries, opened, or nothing when they were not sealed by this server for this page and visitor, its purpose written before them as well.</summary>
    private string? Opened(string posted) =>
        _seal is { } seal && seal.TryOpen(posted, out var plain) && plain.StartsWith(_purpose, StringComparison.Ordinal) ? plain[_purpose.Length..] : null;

    private static string? Read(KeptMember member, ImmutableArray<object?> models) =>
        member.Slot < models.Length && models[member.Slot] is { } model ? member.Read(model) : null;

    private static bool Write(KeptMember member, ImmutableArray<object?> models, string? text) =>
        member.Slot >= models.Length || models[member.Slot] is not { } model || member.Write(model, text);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The kept member {Member} of {Path} threw when its kept value was restored; the post is answered as stale and the page loads anew")]
    private static partial void NotRestored(ILogger logger, Exception error, string member, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The kept member {Member} of {Path} is left out of the page's kept state: it holds more than {Items} items or takes the state past {Length} characters")]
    private static partial void TooLarge(ILogger logger, string member, string path, int items, int length);
}

/// <summary>Where a post's kept values belong: the path it was posted to, the visitor who posted it, how long a sealed state opens, and the log that hears a member left out.</summary>
/// <param name="Path">The request's path, its base included, as the browser sent it.</param>
/// <param name="Visitor">The signed-in user, or the anonymous visitor's id.</param>
/// <param name="Lifetime">How long a written state opens.</param>
/// <param name="Log">Where a kept value that could not be restored or written is reported.</param>
public sealed record KeptScope(string Path, string Visitor, TimeSpan Lifetime, ILogger? Log = null);

/// <summary>
/// Writes the hidden <c>_k</c> field of the post being answered (<see cref="KeptStates"/>), with the sealed values of its
/// kept members that differ from the loaders'; nothing outside a post, for a page that keeps none, or when none differs.
/// </summary>
public sealed record KeepNode : IPlanNode
{
    public static KeepNode Instance { get; } = new();

    public void Write(ref HtmlOutput output, RenderScope scope)
    {
        if (KeptStates.Current?.Written(scope.Models) is not { } written)
        {
            return;
        }

        output.WriteRaw("<input type=\"hidden\" name=\"" + KeptStates.Field + "\" value=\"");
        output.WriteText(written);
        output.WriteRaw("\">");
    }
}
