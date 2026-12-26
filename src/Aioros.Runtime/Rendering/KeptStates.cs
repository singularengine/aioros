using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aioros.Pages;
using Microsoft.Extensions.Logging;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The state the page a post is answered for carries (<see cref="PageDefinition.Kept"/>: its view models' state, found by
/// the build, and the members <c>a:Web.Keep</c> adds), set by the web target for the post: the values the loaders gave
/// its models, restored from the post's sealed <c>_k</c> field before its fields are bound and its command runs, carried
/// onto a model created again after the command, and written back, those that differ from the loaders' values only, by
/// <see cref="KeepNode"/>, with the culture the view models chose when it is not the request's (decision "The framework
/// carries a page's view-model state"). The seal's purpose names the request's path, its visitor and the members, and
/// lives <see cref="KeptScope.Lifetime"/>, so a <c>_k</c> opens only on the page and for the visitor it was written for,
/// and only for a while.
/// </summary>
public sealed partial class KeptStates : IDisposable
{
    /// <summary>The hidden field the kept values travel in.</summary>
    public const string Field = "_k";

    /// <summary>The longest <see cref="Field"/> a post may carry unless the app sets another (<see cref="KeptScope.MaxLength"/>).</summary>
    public const int MaxLength = 65536;

    private const string CultureEntry = "c";

    private const string LeftOutEntry = "o";

    private static readonly AsyncLocal<KeptStates?> Ambient = new();

    private readonly KeptStates? _outer;
    private readonly bool _ambient;
    private readonly ImmutableArray<KeptMember> _members;
    private readonly IStateSeal? _seal;
    private readonly string _purpose;
    private readonly KeptScope _scope;
    private readonly string?[] _loaded;
    private readonly List<(KeptMember Member, string? Text, bool Quiet)> _replays = [];
    private (string Plain, string Sealed)? _written;

    private KeptStates(PageDefinition page, ImmutableArray<object?> models, KeptScope scope, IStateSeal? seal, bool ambient = true)
    {
        _ambient = ambient;
        _outer = ambient ? Ambient.Value : null;
        _members = page.Kept;
        _scope = scope;
        var purpose = Purpose(scope.Path, scope.Visitor, page.Kept);
        _purpose = Digest(purpose) + "\n";
        _seal = seal?.For(purpose, scope.Lifetime);
        _loaded = [.. page.Kept.Select(member => Read(member, models))];
        if (ambient)
        {
            Ambient.Value = this;
        }
    }

    /// <summary>The kept members of the post being answered, or nothing outside one or for a page that keeps none.</summary>
    public static KeptStates? Current => Ambient.Value;

    /// <summary>Why <see cref="Restore"/> or <see cref="Replay"/> refused the post's kept values, or nothing while none was refused.</summary>
    public string? Refusal { get; private set; }

    /// <summary>Why the kept values of a post were refused, for the log of its stale answer.</summary>
    public static string RefusalOf(KeptStates? kept) => kept?.Refusal ?? "its kept state was refused";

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

    /// <summary>
    /// Follows the members of <paramref name="page"/> shown on the desktop at <paramref name="path"/>, with the values the
    /// loaders gave <paramref name="models"/>, so a command's revalidation carries what the command set onto the models
    /// created again (<see cref="Carry"/>, then <see cref="Replay"/>), as a post carries it on the web and as a desktop
    /// Avalonia app keeps its one view model (DESKTOP-158); never the ambient post's, and nothing for a page that keeps none.
    /// </summary>
    public static KeptStates? Follow(PageDefinition page, ImmutableArray<object?> models, string path)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.Kept.IsDefaultOrEmpty || models.IsDefault ? null : new KeptStates(page, models, new KeptScope(path, string.Empty, TimeSpan.Zero) { MaxLength = int.MaxValue }, null, ambient: false);
    }

    /// <summary>The purpose a page's kept values are sealed for: the path they were written on, the visitor they were written for and the page's members.</summary>
    public static string Purpose(string path, string visitor, ImmutableArray<KeptMember> members) =>
        "Aioros.Keep " + path + " " + visitor + " " + string.Join(",", members.Select(static member => member.Slot.ToString(CultureInfo.InvariantCulture) + ":" + member.Path));

    /// <summary>
    /// The line written before the values inside the seal, which a seal that does not derive its keys by purpose checks
    /// as well: <c>Aioros.Keep</c> and a digest of the purpose, so a page with many members does not carry their names.
    /// </summary>
    public static string Digest(string purpose)
    {
        ArgumentNullException.ThrowIfNull(purpose);
        return "Aioros.Keep " + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(purpose)), 0, 18).Replace('+', '-').Replace('/', '_');
    }

    /// <summary>
    /// Restores the post's kept values into <paramref name="models"/>, and the culture its view models chose, or returns
    /// <see langword="false"/> when its <see cref="Field"/> is longer than <see cref="KeptScope.MaxLength"/>, not sealed by
    /// this server for this page and visitor, expired, holds a member, a value or a culture the page does not have, or one
    /// the model throws for, and whenever there is no seal: a post with no <see cref="Field"/>, or an empty one, restores
    /// nothing.
    /// </summary>
    public bool Restore(ImmutableDictionary<string, string> form, ImmutableArray<object?> models)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (!form.TryGetValue(Field, out var posted) || posted.Length == 0)
        {
            return true;
        }

        if (posted.Length > _scope.MaxLength)
        {
            return Refuse($"its kept state ({Field}) is longer than {_scope.MaxLength} characters (SsrOptions.KeptStateMaxLength)");
        }

        if (Opened(posted) is not { } plain)
        {
            return Refuse($"its kept state ({Field}) was not sealed by this server for this path, visitor and page, or has expired");
        }

        var culture = PageCultures.Mark();
        try
        {
            using var document = JsonDocument.Parse(plain, new JsonDocumentOptions { MaxDepth = 2 });
            if (document.RootElement.ValueKind != JsonValueKind.Object || Left(document.RootElement) is not { } left)
            {
                return Refuse($"its kept state ({Field}) does not name the page's members");
            }

            var entries = document.RootElement.EnumerateObject().Where(static kept => kept.Name != LeftOutEntry).ToList();
            var replayed = entries.Where(kept => Replayed(kept.Name, left)).ToList();
            var builders = replayed.Select(static kept => int.Parse(kept.Name, NumberStyles.None, CultureInfo.InvariantCulture)).ToList();
            return entries.Where(kept => !Replayed(kept.Name, left)).All(kept => Restored(kept, models, replay: false, after: Index(kept.Name) is { } index && Built(index, builders)))
                && replayed.TrueForAll(kept => Restored(kept, models, replay: true));
        }
        catch (JsonException)
        {
            return Refuse($"its kept state ({Field}) does not parse");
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
        var carried = new List<(int Index, string? Value)>();
        var left = new HashSet<int>();
        for (var index = 0; index < _members.Length; index++)
        {
            var member = _members[index];
            if (member.Slot >= ran.Length || member.Slot >= fresh.Length || ReferenceEquals(ran[member.Slot], fresh[member.Slot]))
            {
                continue;
            }

            var value = Read(member, ran);
            var changed = !string.Equals(value, _loaded[index], StringComparison.Ordinal);
            _loaded[index] = Read(member, fresh);
            if (changed && Over(member, value))
            {
                left.Add(index);
                LeftOut(index);
            }
            else if (changed)
            {
                carried.Add((index, value));
            }
        }

        var builders = carried.Where(kept => Replays(kept.Index, left) && _members[kept.Index].Replay is not null).Select(static kept => kept.Index).ToList();
        foreach (var (index, value) in carried)
        {
            var member = _members[index];
            if (builders.Contains(index))
            {
                _replays.Add((member, value, false));
            }
            else if (Built(index, builders))
            {
                _replays.Add((member, value, true));
            }
            else
            {
                Write(member, fresh, value);
            }
        }

        PageCultures.NoteSince(culture);
    }

    /// <summary>
    /// The sealed text of the kept values of <paramref name="models"/> that differ from the loaders', and of the culture
    /// the view models chose when it is not the one the request started in, or nothing when none does or there is no seal
    /// to open it again. A member over <see cref="KeptValues.MaxItems"/> items, or one that would take the text past
    /// <see cref="KeptScope.MaxLength"/>, is left out with a warning, so the next post never carries a state it refuses.
    /// The text is sealed once per answer, however many parts of it write it.
    /// </summary>
    public string? Written(ImmutableArray<object?> models)
    {
        if (models.IsDefault || _seal is null)
        {
            return null;
        }

        var changed = new List<(int Index, string? Value)>();
        var left = new SortedSet<int>();
        for (var index = 0; index < _members.Length; index++)
        {
            var value = Read(_members[index], models);
            if (string.Equals(value, _loaded[index], StringComparison.Ordinal))
            {
                continue;
            }

            if (Over(_members[index], value))
            {
                Note(index, left);
                continue;
            }

            changed.Add((index, value));
        }

        var culture = Culture();
        while (changed.Count > 0 || culture is not null)
        {
            var written = Sealed(_purpose + Json(changed, culture, left));
            if (written.Length <= _scope.MaxLength)
            {
                return written;
            }

            if (changed.Count == 0)
            {
                return null;
            }

            var longest = changed.MaxBy(static kept => kept.Value?.Length ?? 0);
            changed.Remove(longest);
            Note(longest.Index, left);
        }

        return null;
    }

    /// <summary>Whether <see cref="Restore"/> or <see cref="Carry"/> left members to restore through their setters (<see cref="Replay"/>).</summary>
    public bool Replaying => _replays.Count > 0;

    /// <summary>
    /// Restores, through their setters, the members <see cref="Restore"/> or <see cref="Carry"/> left for it, after every
    /// other, then the members their hooks build, into what the hooks built (SSR-942): called where the page's models are created (<see cref="IModelThread"/>), as their change hooks may build
    /// Avalonia objects. Returns <see langword="false"/> when one refuses its value or throws.
    /// </summary>
    public bool Replay(ImmutableArray<object?> models)
    {
        var replays = _replays.OrderBy(static replay => replay.Quiet).ToList();
        _replays.Clear();
        foreach (var (member, text, quiet) in replays)
        {
            try
            {
                if (member.Slot < models.Length && models[member.Slot] is { } model && !(quiet ? member.Write(model, text) : member.Replay!(model, text)))
                {
                    return Refuse($"the kept member {member.Path} refused its value");
                }
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                if (_scope.Log is { } log)
                {
                    NotRestored(log, error, member.Path, _scope.Path);
                }

                return Refuse($"the kept member {member.Path} threw when its value was restored");
            }
        }

        return true;
    }

    public void Dispose()
    {
        if (_ambient)
        {
            Ambient.Value = _outer;
        }
    }

    /// <summary>The plain text sealed, the same text sealed once for every part of one answer that writes it.</summary>
    private string Sealed(string plain)
    {
        if (_written is not { } written || !string.Equals(written.Plain, plain, StringComparison.Ordinal))
        {
            written = (plain, _seal!.Seal(plain));
            _written = written;
        }

        return written.Sealed;
    }

    /// <summary>The culture and the UI culture the view models chose, when they are not those the request started in.</summary>
    private static string? Culture() =>
        PageCultures.Following is { } followed && (CultureInfo.CurrentCulture.Name != followed.StartedCulture.Name || CultureInfo.CurrentUICulture.Name != followed.Started.Name)
            ? CultureInfo.CurrentCulture.Name + "|" + CultureInfo.CurrentUICulture.Name
            : null;

    private static string Json(List<(int Index, string? Value)> changed, string? culture, SortedSet<int> left)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var (index, value) in changed)
            {
                writer.WriteString(index.ToString(CultureInfo.InvariantCulture), value);
            }

            if (culture is not null)
            {
                writer.WriteString(CultureEntry, culture);
            }

            if (left.Count > 0)
            {
                writer.WriteString(LeftOutEntry, string.Join(",", left.Select(static index => index.ToString(CultureInfo.InvariantCulture))));
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>The members a post's state names as left out for their size (<see cref="LeftOutEntry"/>), or nothing when the entry is not a list of the page's members.</summary>
    private HashSet<int>? Left(JsonElement root)
    {
        var left = new HashSet<int>();
        if (!root.TryGetProperty(LeftOutEntry, out var entry))
        {
            return left;
        }

        if (entry.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        foreach (var name in entry.GetString()!.Split(','))
        {
            if (!int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index >= _members.Length)
            {
                return null;
            }

            left.Add(index);
        }

        return left;
    }

    /// <summary>Whether a post's entry is a member restored through its setter: one whose hooks build state the page never carries, or a member the post left out.</summary>
    private bool Replayed(string name, HashSet<int> left) =>
        int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < _members.Length && _members[index].Replay is not null && Replays(index, left);

    private static int? Index(string name) => int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var index) ? index : null;

    /// <summary>Whether a member replayed through its setter builds the member at <paramref name="index"/>, which is then written after it, into what its hooks built.</summary>
    private bool Built(int index, List<int> builders) =>
        index < _members.Length && builders.Exists(builder => _members[builder].Slot == _members[index].Slot && !_members[builder].Builds.IsDefaultOrEmpty && _members[builder].Builds.Contains(_members[index].Path));

    private bool Replays(int index, IReadOnlySet<int> left)
    {
        var member = _members[index];
        return member.Replays || (!member.Builds.IsDefaultOrEmpty && left.Any(other => _members[other].Slot == member.Slot && member.Builds.Contains(_members[other].Path)));
    }

    private void Note(int index, SortedSet<int> left)
    {
        left.Add(index);
        LeftOut(index);
    }

    private bool Restored(JsonProperty kept, ImmutableArray<object?> models, bool replay, bool after = false)
    {
        if (kept.Name == CultureEntry)
        {
            return (kept.Value.ValueKind == JsonValueKind.String && Chose(kept.Value.GetString()!)) || Refuse($"its kept state ({Field}) names a culture this server does not have");
        }

        if (!int.TryParse(kept.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index >= _members.Length
            || kept.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
        {
            return Refuse($"its kept state ({Field}) names a member the page does not keep");
        }

        try
        {
            var member = _members[index];
            var text = kept.Value.GetString();
            if ((replay && member.Replay is not null) || after)
            {
                _replays.Add((member, text, after));
                return true;
            }

            return Write(member, models, text) || Refuse($"the kept value of {member.Path} does not parse");
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            if (_scope.Log is { } log)
            {
                NotRestored(log, error, _members[index].Path, _scope.Path);
            }

            return Refuse($"the kept member {_members[index].Path} threw when its value was restored");
        }
    }

    private bool Refuse(string reason)
    {
        Refusal = reason;
        return false;
    }

    /// <summary>Puts the post in the culture and the UI culture its view models chose before, as the desktop's thread kept them.</summary>
    private static bool Chose(string names)
    {
        var parts = names.Split('|');
        if (parts.Length != 2)
        {
            return false;
        }

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(parts[0], predefinedOnly: true);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(parts[1], predefinedOnly: true);
            return true;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }

    private static bool Over(KeptMember member, string? value) => member.Collection && value is not null && !KeptValues.TrySplit(value, out _);

    private void LeftOut(int index)
    {
        if (_scope.Log is { } log)
        {
            TooLarge(log, _members[index].Path, _scope.Path, KeptValues.MaxItems, _scope.MaxLength);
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "The kept member {Member} of {Path} is left out of the page's kept state: it holds more than {Items} items or takes the state past {Length} characters (SsrOptions.KeptStateMaxLength); name it in the page's a:Web.Forget if each post may build it again")]
    private static partial void TooLarge(ILogger logger, string member, string path, int items, int length);
}

/// <summary>Where a post's kept values belong: the path it was posted to, the visitor who posted it, how long a sealed state opens, and the log that hears a member left out.</summary>
/// <param name="Path">The request's path, its base included, as the browser sent it.</param>
/// <param name="Visitor">The signed-in user, or the anonymous visitor's id.</param>
/// <param name="Lifetime">How long a written state opens.</param>
/// <param name="Log">Where a kept value that could not be restored or written is reported.</param>
public sealed record KeptScope(string Path, string Visitor, TimeSpan Lifetime, ILogger? Log = null)
{
    /// <summary>The longest sealed state written and accepted, <see cref="KeptStates.MaxLength"/> unless the app sets another.</summary>
    public int MaxLength { get; init; } = KeptStates.MaxLength;
}

/// <summary>
/// Writes the hidden <c>_k</c> field of every answer the request's seal can seal for (<see cref="StateSeals"/>), as Web
/// Forms wrote its view state on every page: in a post's answer, the sealed values of its kept members that differ from
/// the loaders' (<see cref="KeptStates"/>), empty when none differs, outside a post or for a page that carries none;
/// nothing without a seal. Its value is left out of what a slot region's hashes cover, and a region answer carries it in
/// <see cref="Header"/>, so a state that changed does not make every answer the whole page.
/// </summary>
public sealed record KeepNode : IPlanNode
{
    /// <summary>The header a region answer carries the post's <see cref="KeptStates.Field"/> in, empty when it is.</summary>
    public const string Header = "X-Aioros-Keep";

    public static KeepNode Instance { get; } = new();

    public void Write(ref HtmlOutput output, RenderScope scope)
    {
        if (StateSeals.Current is null)
        {
            return;
        }

        var written = KeptStates.Current?.Written(scope.Models) ?? string.Empty;
        output.WriteRaw("<input type=\"hidden\" name=\"" + KeptStates.Field + "\" value=\"");
        var start = output.Regions?.At;
        output.WriteText(written);
        if (start is { } at)
        {
            output.Regions!.LeaveOut(at);
        }

        output.WriteRaw("\">");
    }
}
