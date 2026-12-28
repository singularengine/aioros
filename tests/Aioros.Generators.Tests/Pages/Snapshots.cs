using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Aioros.Pages;

namespace Aioros.Generators.Tests.Pages;

/// <summary>Takes a page's snapshot as the web does around a post and restores it into models created anew.</summary>
internal static class Snapshots
{
    /// <summary>The delta between the models as built and as <paramref name="act"/> leaves them, as the post's JSON entries.</summary>
    public static string Taken(PageDefinition page, object?[] models, Action act)
    {
        var snapshot = page.Snapshot!;
        var baseline = ModelGraph.Capture(snapshot, [.. models]);
        act();
        var current = ModelGraph.Capture(snapshot, [.. models]);
        Assert.Null(current.Problem);
        return SnapshotDelta.Between(snapshot, baseline, current).Json();
    }

    /// <summary>Restores entries into models created anew, returning why they were refused, or nothing when they were restored.</summary>
    public static string? Restored(PageDefinition page, string entries, params object?[] models)
    {
        using var restore = SnapshotRestore.Read(page.Snapshot!, Encoding.UTF8.GetBytes(entries), [], out var why);
        if (restore is null)
        {
            return why;
        }

        return restore.Apply([.. models]) ? null : restore.Refusal ?? "refused";
    }

    /// <summary>Takes the snapshot of <paramref name="act"/> on <paramref name="built"/> and restores it into <paramref name="fresh"/>, which must take it.</summary>
    public static string Carry(PageDefinition page, object built, Action act, object fresh)
    {
        var entries = Taken(page, [built], act);
        Assert.Null(Restored(page, entries, fresh));
        return entries;
    }

    /// <summary>
    /// A post as the web answers it: the graph of the models built for it is the baseline, the last post's entries are
    /// restored into them, <paramref name="act"/> runs, and what differs from the baseline is the next post's entries.
    /// </summary>
    public static string Posted(PageDefinition page, object fresh, string? entries, Action act)
    {
        var snapshot = page.Snapshot!;
        var baseline = ModelGraph.Capture(snapshot, [fresh]);
        if (entries is not null)
        {
            using var restore = SnapshotRestore.Read(snapshot, Encoding.UTF8.GetBytes(entries), [], out var why);
            Assert.Null(why);
            Assert.True(restore!.Apply([fresh]), restore.Refusal);
            baseline = baseline.Rebased(restore);
        }

        act();
        return SnapshotDelta.Between(snapshot, baseline, ModelGraph.Capture(snapshot, [fresh])).Json();
    }

    /// <summary>
    /// A post as <see cref="Posted"/> answers it, with the digests of the members its entries name: the last post's entries
    /// are restored except under the members whose data changed since (<see cref="ModelGraph.Drifted"/>).
    /// </summary>
    public static (string Entries, SnapshotBaseline Bases) Based(PageDefinition page, object fresh, (string Entries, SnapshotBaseline Bases)? last, Action act)
    {
        var snapshot = page.Snapshot!;
        var baseline = ModelGraph.Capture(snapshot, [fresh]);
        if (last is { } posted)
        {
            using var restore = SnapshotRestore.Read(snapshot, Encoding.UTF8.GetBytes(posted.Entries), [], baseline.Drifted(posted.Bases), out var why);
            Assert.Null(why);
            Assert.True(restore!.Apply([fresh]), restore.Refusal);
            baseline = baseline.Rebased(restore);
        }

        act();
        var delta = SnapshotDelta.Between(snapshot, baseline, ModelGraph.Capture(snapshot, [fresh]));
        return (delta.Json(), delta.Bases(baseline));
    }

    /// <summary>The number of entries a snapshot holds.</summary>
    public static int Entries(string entries)
    {
        using var document = JsonDocument.Parse(entries);
        return document.RootElement.GetArrayLength();
    }

    public static object? Get(object target, string member) =>
        target.GetType().GetProperty(member)?.GetValue(target) ?? Field(target, member);

    public static void Set(object target, string member, object? value) => target.GetType().GetProperty(member)!.SetValue(target, value);

    public static object? Call(object target, string method, params object?[] arguments) =>
        target.GetType().GetMethod(method, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(target, arguments);

    public static object? Field(object target, string name)
    {
        for (var type = target.GetType(); type is not null; type = type.BaseType)
        {
            if (type.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) is { } field)
            {
                return field.GetValue(target);
            }
        }

        return null;
    }

    public static ImmutableArray<object?> Models(params object?[] models) => [.. models];
}
