using System.Buffers;
using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Aioros.Pages;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The kept members of the page a post is answered for (<c>a:Web.Keep</c>, <see cref="PageDefinition.Kept"/>), set by the
/// web target for the post: the values the loaders gave its models, restored from the post's sealed <c>_k</c> field
/// before its fields are bound and its command runs, carried onto a model created again after the command, and written
/// back, those that differ from the loaders' values only, by <see cref="KeepNode"/> (decision "Kept page state").
/// </summary>
public sealed class KeptStates : IDisposable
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
    private readonly string?[] _loaded;

    private KeptStates(PageDefinition page, ImmutableArray<object?> models, IStateSeal? seal)
    {
        _outer = Ambient.Value;
        _members = page.Kept;
        _purpose = "Aioros.Keep " + page.Route + " " + string.Join(",", page.Kept.Select(static member => member.Slot.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + member.Path)) + "\n";
        _seal = seal?.For(_purpose[..^1]);
        _loaded = [.. page.Kept.Select(member => Read(member, models))];
        Ambient.Value = this;
    }

    /// <summary>The kept members of the post being answered, or nothing outside one or for a page that keeps none.</summary>
    public static KeptStates? Current => Ambient.Value;

    /// <summary>
    /// Starts keeping the members of <paramref name="page"/> for a post, with the values the loaders gave
    /// <paramref name="models"/>, sealed with the request's seal (<see cref="StateSeals.Current"/>); nothing for a page
    /// that keeps none.
    /// </summary>
    public static KeptStates? Begin(PageDefinition page, ImmutableArray<object?> models)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.Kept.IsDefaultOrEmpty || models.IsDefault ? null : new KeptStates(page, models, StateSeals.Current);
    }

    /// <summary>
    /// Restores the post's kept values into <paramref name="models"/>, or returns <see langword="false"/> when its
    /// <see cref="Field"/> is too long, not sealed by this server for this page, or holds a member or a value the page
    /// does not have: a post with no <see cref="Field"/> restores nothing.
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

        try
        {
            using var document = JsonDocument.Parse(plain, new JsonDocumentOptions { MaxDepth = 2 });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            foreach (var kept in document.RootElement.EnumerateObject())
            {
                if (!int.TryParse(kept.Name, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index) || index >= _members.Length
                    || kept.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)
                    || !Write(_members[index], models, kept.Value.GetString()))
                {
                    return false;
                }
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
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
            if (changed)
            {
                Write(member, fresh, left);
            }
        }
    }

    /// <summary>The sealed text of the kept values of <paramref name="models"/> that differ from the loaders', or nothing when none does.</summary>
    public string? Written(ImmutableArray<object?> models)
    {
        if (models.IsDefault)
        {
            return null;
        }

        ArrayBufferWriter<byte>? buffer = null;
        Utf8JsonWriter? writer = null;
        for (var index = 0; index < _members.Length; index++)
        {
            var value = Read(_members[index], models);
            if (string.Equals(value, _loaded[index], StringComparison.Ordinal))
            {
                continue;
            }

            if (writer is null)
            {
                buffer = new ArrayBufferWriter<byte>();
                writer = new Utf8JsonWriter(buffer);
                writer.WriteStartObject();
            }

            writer.WriteString(index.ToString(System.Globalization.CultureInfo.InvariantCulture), value);
        }

        if (writer is null)
        {
            return null;
        }

        writer.WriteEndObject();
        writer.Dispose();
        var plain = _purpose + Encoding.UTF8.GetString(buffer!.WrittenSpan);
        return _seal is { } seal ? seal.Seal(plain) : plain;
    }

    public void Dispose() => Ambient.Value = _outer;

    /// <summary>The kept values a post carries, opened, or nothing when they were not sealed by this server for this page, its purpose written before them as well.</summary>
    private string? Opened(string posted)
    {
        var plain = posted;
        if (_seal is not null && !_seal.TryOpen(posted, out plain))
        {
            return null;
        }

        return plain.StartsWith(_purpose, StringComparison.Ordinal) ? plain[_purpose.Length..] : null;
    }

    private static string? Read(KeptMember member, ImmutableArray<object?> models) =>
        member.Slot < models.Length && models[member.Slot] is { } model ? member.Read(model) : null;

    private static bool Write(KeptMember member, ImmutableArray<object?> models, string? text) =>
        member.Slot >= models.Length || models[member.Slot] is not { } model || member.Write(model, text);
}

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
