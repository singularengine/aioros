using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aioros.Pages;
using Microsoft.Extensions.Logging;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The view-model state the page a post is answered for carries (<see cref="PageDefinition.Snapshot"/>), set by the web
/// target for the post: the graph its loaders built is noted first, the post's sealed <c>_k</c> snapshot is opened and
/// restored into that graph before the post's fields are bound and its command runs, what the command left is carried
/// onto models created again after it, and <see cref="KeepNode"/> writes back what differs from the graph the loaders
/// built, compressed, with the culture the view models chose when it is not the request's (decision "The framework
/// snapshots a page's view-model graph"). The seal's purpose names the request's path, its visitor and a digest of the
/// page's graph, and lives <see cref="KeptScope.Lifetime"/>, so a <c>_k</c> opens only on the page, for the visitor and in
/// the build it was written for, and only for a while.
/// </summary>
public sealed partial class KeptStates : IDisposable
{
    /// <summary>The hidden field the snapshot travels in.</summary>
    public const string Field = "_k";

    /// <summary>The longest <see cref="Field"/> a post may carry unless the app sets another (<see cref="KeptScope.MaxLength"/>).</summary>
    public const int MaxLength = 65536;

    /// <summary>The most bytes a snapshot opens to once decompressed.</summary>
    public const int MaxOpened = 8 * 1024 * 1024;

    private const string CultureEntry = "c";

    private const string LeftOutEntry = "o";

    private const string GraphEntry = "g";

    private const string BasesEntry = "b";

    private const int MaxBases = 4096;

    private const byte Plain = (byte)'J';

    private const byte Compressed = (byte)'B';

    private const int CompressFrom = 512;

    private static readonly AsyncLocal<KeptStates?> Ambient = new();

    private readonly KeptStates? _outer;
    private readonly bool _ambient;
    private readonly PageSnapshot _page;
    private readonly IStateSeal? _seal;
    private readonly byte[] _purpose;
    private readonly KeptScope _scope;
    private ModelGraph _baseline;
    private SnapshotRestore? _pending;
    private (string Plain, string Sealed)? _written;

    private KeptStates(PageSnapshot page, ImmutableArray<object?> models, KeptScope scope, IStateSeal? seal, bool ambient = true)
    {
        _ambient = ambient;
        _outer = ambient ? Ambient.Value : null;
        _page = page;
        _scope = scope;
        var purpose = Purpose(scope.Path, scope.Visitor, page);
        _purpose = Encoding.UTF8.GetBytes(Digest(purpose) + "\n");
        _seal = seal?.For(purpose, scope.Lifetime);
        _baseline = ModelGraph.Capture(page, models);
        if (ambient)
        {
            Ambient.Value = this;
        }
    }

    /// <summary>The kept state of the post being answered, or nothing outside a post or for a page that carries none.</summary>
    public static KeptStates? Current => Ambient.Value;

    /// <summary>Why the posted state was refused, or nothing.</summary>
    public string? Refusal { get; private set; }

    /// <summary>Whether a snapshot waits to be restored by <see cref="Apply"/>.</summary>
    public bool Pending => _pending is not null;

    /// <summary>Why a post's kept state was refused, for its log.</summary>
    /// <param name="kept">The post's kept state.</param>
    /// <returns>The reason.</returns>
    public static string RefusalOf(KeptStates? kept) => kept?.Refusal ?? "its kept state was refused";

    /// <summary>Notes the graph the loaders built for a post's <paramref name="models"/>, making it the current kept state until disposed.</summary>
    /// <param name="page">The page.</param>
    /// <param name="models">The models its loaders built.</param>
    /// <param name="scope">The path, the visitor and the limits the state is bound to.</param>
    /// <returns>The kept state, or nothing for a page whose models hold no graph.</returns>
    public static KeptStates? Begin(PageDefinition page, ImmutableArray<object?> models, KeptScope scope)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(scope);
        return page.Snapshot is null || models.IsDefault ? null : new KeptStates(page.Snapshot, models, scope, StateSeals.Current);
    }

    /// <summary>Notes the graph of models shown without a seal (the desktop's), to carry a command's state across their revalidation.</summary>
    /// <param name="page">The page.</param>
    /// <param name="models">The models.</param>
    /// <param name="path">The page's path.</param>
    /// <returns>The kept state, or nothing for a page whose models hold no graph.</returns>
    public static KeptStates? Follow(PageDefinition page, ImmutableArray<object?> models, string path)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.Snapshot is null || models.IsDefault ? null : new KeptStates(page.Snapshot, models, new KeptScope(path, string.Empty, TimeSpan.Zero) { MaxLength = int.MaxValue }, null, ambient: false);
    }

    /// <summary>The seal's purpose for a page's snapshot: its path, its visitor and its graph's digest.</summary>
    /// <param name="path">The request's path.</param>
    /// <param name="visitor">The visitor.</param>
    /// <param name="page">The page's graph.</param>
    /// <returns>The purpose.</returns>
    public static string Purpose(string path, string visitor, PageSnapshot page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return "Aioros.Keep " + path + " " + visitor + " " + page.Schema;
    }

    /// <summary>The digest of a purpose a snapshot starts with, which names no member.</summary>
    /// <param name="purpose">The purpose.</param>
    /// <returns>The digest.</returns>
    public static string Digest(string purpose)
    {
        ArgumentNullException.ThrowIfNull(purpose);
        return "Aioros.Keep " + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(purpose)), 0, 18).Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Opens the post's sealed snapshot and reads it, choosing the culture it names; <see cref="Apply"/> restores it.</summary>
    /// <param name="form">The post's form.</param>
    /// <returns>Whether the snapshot, if any, was this server's for this page and visitor and reads.</returns>
    public bool Restore(ImmutableDictionary<string, string> form)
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
            return Refuse($"its kept state ({Field}) was not sealed by this server for this path, visitor and build, or has expired");
        }

        try
        {
            using var document = JsonDocument.Parse(plain, new JsonDocumentOptions { MaxDepth = SnapshotRestore.MaxDepth + 4 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || Dropped(root) is not { } dropped)
            {
                return Refuse($"its kept state ({Field}) does not parse");
            }

            if (root.TryGetProperty(CultureEntry, out var culture) && !(culture.ValueKind == JsonValueKind.String && Chose(culture.GetString()!)))
            {
                return Refuse($"its kept state ({Field}) names a culture this server does not have");
            }

            if (!root.TryGetProperty(GraphEntry, out var graph))
            {
                return true;
            }

            if (Bases(root) is not { } bases)
            {
                return Refuse($"its kept state ({Field}) does not parse");
            }

            var drifted = _baseline.Drifted(bases);
            NoteDrift(drifted);
            _pending = SnapshotRestore.Read(_page, Encoding.UTF8.GetBytes(graph.GetRawText()), dropped, drifted, out var why);
            return _pending is not null || Refuse($"its kept state ({Field}) does not parse: {why}");
        }
        catch (JsonException)
        {
            return Refuse($"its kept state ({Field}) does not parse");
        }
    }

    /// <summary>Restores the snapshot <see cref="Restore"/> or <see cref="Carry"/> read into <paramref name="models"/>, on the thread that runs the post.</summary>
    /// <param name="models">The page's models.</param>
    /// <returns>Whether it was taken back.</returns>
    public bool Apply(ImmutableArray<object?> models)
    {
        if (_pending is not { } pending)
        {
            return true;
        }

        _pending = null;
        var culture = PageCultures.Mark();
        try
        {
            if (pending.Apply(models))
            {
                return true;
            }

            if (_scope.Log is { } log)
            {
                NotRestored(log, _scope.Path, pending.Refusal!);
            }

            return Refuse($"its kept state ({Field}) could not be restored: {pending.Refusal}");
        }
        finally
        {
            pending.Dispose();
            PageCultures.NoteSince(culture);
        }
    }

    /// <summary>
    /// Carries what a command left in <paramref name="ran"/> onto <paramref name="fresh"/>, the models a revalidation created
    /// again, as what differs from the graph the loaders had built; <see cref="Apply"/> on <paramref name="fresh"/> restores
    /// it. A model the revalidation kept holds its state already.
    /// </summary>
    /// <param name="ran">The models the command ran on.</param>
    /// <param name="fresh">The models created again.</param>
    public void Carry(ImmutableArray<object?> ran, ImmutableArray<object?> fresh)
    {
        if (ran.IsDefault || fresh.IsDefault)
        {
            return;
        }

        bool Again(int slot) => slot < ran.Length && slot < fresh.Length && !ReferenceEquals(ran[slot], fresh[slot]);
        var delta = SnapshotDelta.Between(_page, _baseline, ModelGraph.Capture(_page, ran, Again));
        _baseline = _baseline.With(ModelGraph.Capture(_page, fresh, Again), Again);
        _pending?.Dispose();
        _pending = delta.IsEmpty ? null : SnapshotRestore.Read(_page, Encoding.UTF8.GetBytes(delta.Json()), [], out _);
    }

    /// <summary>
    /// The sealed snapshot of what <paramref name="models"/> hold that differs from the graph the loaders built, compressed,
    /// or nothing when nothing differs or the page has no seal; a member that would take it past the longest state a post
    /// may carry is left out, the largest first, and named in a warning.
    /// </summary>
    /// <param name="models">The page's models as the post left them.</param>
    /// <returns>The sealed text.</returns>
    public string? Written(ImmutableArray<object?> models)
    {
        if (models.IsDefault || _seal is null)
        {
            return null;
        }

        var current = ModelGraph.Capture(_page, models);
        if (current.Problem is { } problem)
        {
            if (_scope.Log is { } log)
            {
                NotWalked(log, _scope.Path, problem);
            }

            return null;
        }

        var delta = SnapshotDelta.Between(_page, _baseline, current);
        var culture = Culture();
        while (!delta.IsEmpty || culture is not null || delta.Dropped.Count > 0)
        {
            var written = Sealed(Json(delta, culture, delta.Bases(_baseline)));
            if (written.Length <= _scope.MaxLength)
            {
                return written;
            }

            if (delta.Largest() is not { } largest)
            {
                return null;
            }

            delta.Drop(largest);
            if (_scope.Log is { } log)
            {
                TooLarge(log, delta.Name(largest), _scope.Path, _scope.MaxLength);
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _pending?.Dispose();
        _pending = null;
        if (_ambient)
        {
            Ambient.Value = _outer;
        }
    }

    private static string Json(SnapshotDelta delta, string? culture, IReadOnlyDictionary<string, string> bases)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            if (culture is not null)
            {
                writer.WriteString(CultureEntry, culture);
            }

            if (delta.Dropped.Count > 0)
            {
                writer.WriteStartArray(LeftOutEntry);
                foreach (var dropped in delta.Dropped)
                {
                    writer.WriteStringValue(dropped);
                }

                writer.WriteEndArray();
            }

            if (bases.Count > 0)
            {
                writer.WriteStartObject(BasesEntry);
                foreach (var (member, digest) in bases.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
                {
                    writer.WriteString(member, digest);
                }

                writer.WriteEndObject();
            }

            if (!delta.IsEmpty)
            {
                writer.WritePropertyName(GraphEntry);
                delta.Write(writer);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private string Sealed(string plain)
    {
        if (_written is { } written && string.Equals(written.Plain, plain, StringComparison.Ordinal))
        {
            return written.Sealed;
        }

        var text = Encoding.UTF8.GetBytes(plain);
        var packed = text.Length >= CompressFrom ? Pack(text) : null;
        var body = packed ?? text;
        var payload = new byte[_purpose.Length + 1 + body.Length];
        _purpose.CopyTo(payload, 0);
        payload[_purpose.Length] = packed is null ? Plain : Compressed;
        body.CopyTo(payload, _purpose.Length + 1);
        var result = _seal!.SealBytes(payload);
        _written = (plain, result);
        return result;
    }

    private static byte[]? Pack(byte[] text)
    {
        var buffer = new byte[BrotliEncoder.GetMaxCompressedLength(text.Length)];
        return BrotliEncoder.TryCompress(text, buffer, out var written, quality: 5, window: 22) && written < text.Length ? buffer[..written] : null;
    }

    private string? Opened(string posted)
    {
        if (_seal is not { } seal || !seal.TryOpenBytes(posted, out var payload) || payload.Length <= _purpose.Length || !payload.AsSpan(0, _purpose.Length).SequenceEqual(_purpose))
        {
            return null;
        }

        var body = payload.AsSpan(_purpose.Length + 1);
        return payload[_purpose.Length] switch
        {
            Plain => Encoding.UTF8.GetString(body),
            Compressed => Unpacked(body),
            _ => null,
        };
    }

    private static string? Unpacked(ReadOnlySpan<byte> body)
    {
        using var input = new MemoryStream(body.ToArray());
        using var brotli = new BrotliStream(input, CompressionMode.Decompress);
        var output = new ArrayBufferWriter<byte>();
        try
        {
            while (brotli.Read(output.GetSpan(16384)) is var read and > 0)
            {
                output.Advance(read);
                if (output.WrittenCount > MaxOpened)
                {
                    return null;
                }
            }
        }
        catch (InvalidDataException)
        {
            return null;
        }

        return Encoding.UTF8.GetString(output.WrittenSpan);
    }

    private static ImmutableArray<string>? Dropped(JsonElement root)
    {
        if (!root.TryGetProperty(LeftOutEntry, out var entry))
        {
            return [];
        }

        if (entry.ValueKind != JsonValueKind.Array || entry.EnumerateArray().Any(static item => item.ValueKind != JsonValueKind.String))
        {
            return null;
        }

        return [.. entry.EnumerateArray().Select(static item => item.GetString()!)];
    }

    private void NoteDrift(SnapshotDrift drifted)
    {
        if (drifted.Changed.Count > 0 && _scope.Log is { } log && log.IsEnabled(LogLevel.Information))
        {
            var members = string.Join(", ", drifted.Changed.Order(StringComparer.Ordinal).Select(member => drifted.Reshaped.Contains(member) ? member + " (moved)" : member));
            Drifted(log, _scope.Path, members);
        }
    }

    private static Dictionary<string, string>? Bases(JsonElement root)
    {
        if (!root.TryGetProperty(BasesEntry, out var entry))
        {
            return [];
        }

        if (entry.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var bases = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var member in entry.EnumerateObject())
        {
            if (bases.Count >= MaxBases || member.Name.Length > ModelGraph.MaxPlace || member.Value.ValueKind != JsonValueKind.String || !bases.TryAdd(member.Name, member.Value.GetString()!))
            {
                return null;
            }
        }

        return bases;
    }

    private static string? Culture() =>
        PageCultures.Following is { } followed && (CultureInfo.CurrentCulture.Name != followed.StartedCulture.Name || CultureInfo.CurrentUICulture.Name != followed.Started.Name)
            ? CultureInfo.CurrentCulture.Name + "|" + CultureInfo.CurrentUICulture.Name
            : null;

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

    private bool Refuse(string reason)
    {
        Refusal = reason;
        return false;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The kept state of {Path} could not be restored into the view models built anew: {Reason}; the post is answered as stale and the page loads anew")]
    private static partial void NotRestored(ILogger logger, string path, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "The data the loaders of {Path} build under {Members} changed since its kept state was written: a member whose objects moved stays as the loaders built it, and under the others only what the post changed on objects that kept their place is restored")]
    private static partial void Drifted(ILogger logger, string path, string members);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The view models of {Path} are not carried to the next post: {Problem}; name what each post may build again in the page's a:Web.Forget")]
    private static partial void NotWalked(ILogger logger, string path, string problem);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The member {Member} of {Path} is left out of the page's kept state: it takes the state past {Length} characters (SsrOptions.KeptStateMaxLength); name it in the page's a:Web.Forget if each post may build it again")]
    private static partial void TooLarge(ILogger logger, string member, string path, int length);
}

/// <summary>The path, the visitor and the limits a post's kept state is bound to.</summary>
/// <param name="Path">The request's path.</param>
/// <param name="Visitor">The visitor: the signed-in user's name identifier, or the anonymous visitor's id.</param>
/// <param name="Lifetime">How long a written state opens.</param>
/// <param name="Log">Where a state left out or not restored is warned of.</param>
public sealed record KeptScope(string Path, string Visitor, TimeSpan Lifetime, ILogger? Log = null)
{
    /// <summary>The longest <see cref="KeptStates.Field"/> a post may carry.</summary>
    public int MaxLength { get; init; } = KeptStates.MaxLength;
}

/// <summary>Writes the page's hidden <c>_k</c> field with the post's sealed snapshot (<see cref="KeptStates.Written"/>), empty outside a post, so a compiled plan stays reusable.</summary>
public sealed record KeepNode : IPlanNode
{
    /// <summary>The header a region answer carries the snapshot in.</summary>
    public const string Header = "X-Aioros-Keep";

    /// <summary>The node.</summary>
    public static KeepNode Instance { get; } = new();

    /// <inheritdoc/>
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
