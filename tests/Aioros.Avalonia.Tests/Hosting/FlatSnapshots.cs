using System.Collections.Immutable;
using Aioros.Pages;

namespace Aioros.Tests.Snapshots;

/// <summary>A member of a <see cref="FlatSnapshots"/> graph: its text, how it is written back, and whether it is always restored through its setter.</summary>
/// <typeparam name="T">The model's type.</typeparam>
/// <param name="Name">The member.</param>
/// <param name="Read">Reads its text.</param>
/// <param name="Write">Writes it back, or returns <see langword="false"/> for a text it does not read.</param>
internal sealed record FlatMember<T>(string Name, Func<T, string?> Read, Func<T, string?, bool> Write)
{
    /// <summary>Writes the member through its setter, after the rest of the graph, instead of into its storage.</summary>
    public Func<T, string?, bool>? Replay { get; init; }

    /// <summary>The members its change hooks build: when one is left out of a snapshot, this member is restored through <see cref="Replay"/>.</summary>
    public ImmutableArray<string> Builds { get; init; } = [];

    /// <summary>The number of groups the member's text is written inside, as a struct within a tuple is.</summary>
    public int Depth { get; init; }
}

/// <summary>
/// The snapshot descriptor the build would write for a page whose one model, in one slot, holds only text members: the
/// runtime's tests use it where the page definition is written by hand rather than generated.
/// </summary>
internal static class FlatSnapshots
{
    /// <summary>The digest a flat graph is sealed with.</summary>
    public const string Schema = "flat";

    /// <summary>The snapshot of a page whose model of <typeparamref name="T"/> is in <paramref name="slot"/> of <paramref name="slots"/>.</summary>
    public static PageSnapshot Of<T>(int slot, int slots, params FlatMember<T>[] members)
        where T : class
    {
        var type = new SnapshotType
        {
            Name = typeof(T).FullName!,
            Kind = SnapshotKind.Members,
            Fields = [.. members.Select(static member => member.Name)],
            Read = (model, parts) =>
            {
                foreach (var member in members)
                {
                    Wrote(parts, member, (T)model);
                }
            },
            Fill = (model, fill) =>
            {
                for (var index = 0; index < members.Length; index++)
                {
                    Filled(fill, members[index], index, (T)model);
                }
            },
        };
        var roots = Enumerable.Range(0, slots).Select(at => at == slot ? (Func<object, int>?)(static model => model is T ? 0 : -1) : null);
        return new PageSnapshot([type], [.. roots], Schema)
        {
            Replays = [.. members.Select(static (member, index) => (member, index)).Where(static found => found.member.Replay is not null && found.member.Builds.IsEmpty).Select(static found => PageSnapshot.Key(0, found.index))],
            Builders = members.Select(static (member, index) => (member, index)).Where(static found => !found.member.Builds.IsEmpty)
                .ToImmutableDictionary(static found => PageSnapshot.Key(0, found.index), found => found.member.Builds.Select(name => PageSnapshot.Key(0, Array.FindIndex(members, other => other.Name == name))).ToImmutableArray()),
        };
    }

    /// <summary>The plain text of a sealed snapshot of one model's members, as <c>KeptStates</c> writes it before sealing.</summary>
    public static byte[] Plain(string digest, string json)
    {
        var text = System.Text.Encoding.UTF8.GetBytes(json);
        var head = System.Text.Encoding.UTF8.GetBytes(digest + "\n");
        return [.. head, (byte)'J', .. text];
    }

    /// <summary>The snapshot's JSON for changed members of the model in <paramref name="slot"/>, by field index.</summary>
    public static string Changed(int slot, params (int Field, string? Text)[] fields) =>
        "{\"g\":[[\"" + slot + "\",\"\",{" + string.Join(",", fields.Select(static field => "\"" + field.Field + "\":" + (field.Text is null ? "null" : System.Text.Json.JsonSerializer.Serialize(field.Text)))) + "}]]}";

    private static void Wrote<T>(SnapshotParts parts, FlatMember<T> member, T model)
    {
        for (var level = 0; level < member.Depth; level++)
        {
            parts.Open();
        }

        parts.Text(member.Read(model));
        for (var level = 0; level < member.Depth; level++)
        {
            parts.Close();
        }
    }

    private static void Filled<T>(SnapshotFill fill, FlatMember<T> member, int index, T target)
    {
        var opened = 0;
        while (opened < member.Depth && fill.Open() >= 0)
        {
            opened++;
        }

        if (opened == member.Depth && fill.Text(out var text))
        {
            fill.Assign(0, index, () => Written(fill, member.Write(target, text)), () => Written(fill, (member.Replay ?? member.Write)(target, text)));
        }

        for (var level = 0; level < opened; level++)
        {
            fill.Close();
        }
    }

    private static void Written(SnapshotFill fill, bool written)
    {
        if (!written)
        {
            fill.Refuse("does not read as its member's type");
        }
    }
}

