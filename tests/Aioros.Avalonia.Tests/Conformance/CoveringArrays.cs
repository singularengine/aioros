using System.Collections.Immutable;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>
/// Covering arrays over factors with a number of levels each, built deterministically (no randomness, so a run's cases
/// are the same on every machine). <see cref="Pairs"/> is the greedy one-row-at-a-time construction of AETG (Cohen et al.,
/// "The AETG System", IEEE TSE 1997) seeded by the first uncovered pair, as Microsoft's PICT builds its pairwise suites:
/// every level of every factor meets every level of every other factor in some row. <see cref="Each"/> is strength one:
/// every level of every factor appears in some row.
/// </summary>
internal static class CoveringArrays
{
    public static ImmutableArray<ImmutableArray<int>> Pairs(IReadOnlyList<int> sizes)
    {
        ArgumentNullException.ThrowIfNull(sizes);
        if (sizes.Count < 2)
        {
            return Each(sizes);
        }

        var uncovered = new SortedSet<(int F, int L, int G, int M)>(AllPairs(sizes));
        var uses = sizes.Select(static size => new int[size]).ToArray();
        var rows = ImmutableArray.CreateBuilder<ImmutableArray<int>>();
        while (uncovered.Count > 0)
        {
            var row = Row(sizes, uncovered, uses);
            for (var f = 0; f < row.Length; f++)
            {
                uses[f][row[f]]++;
                uncovered.RemoveWhere(pair => pair.F == f && pair.L == row[f] && pair.M == row[pair.G]);
            }

            rows.Add([.. row]);
        }

        return rows.ToImmutable();
    }

    public static ImmutableArray<ImmutableArray<int>> Each(IReadOnlyList<int> sizes)
    {
        ArgumentNullException.ThrowIfNull(sizes);
        var count = sizes.Count == 0 ? 0 : sizes.Max();
        return [.. Enumerable.Range(0, count).Select(row => sizes.Select((size, factor) => (row + factor) % size).ToImmutableArray())];
    }

    private static IEnumerable<(int F, int L, int G, int M)> AllPairs(IReadOnlyList<int> sizes) =>
        from f in Enumerable.Range(0, sizes.Count)
        from g in Enumerable.Range(f + 1, sizes.Count - f - 1)
        from l in Enumerable.Range(0, sizes[f])
        from m in Enumerable.Range(0, sizes[g])
        select (f, l, g, m);

    /// <summary>A row holding the first uncovered pair, each other factor at the level covering most uncovered pairs with the factors set so far (the least used on a tie).</summary>
    private static int[] Row(IReadOnlyList<int> sizes, SortedSet<(int F, int L, int G, int M)> uncovered, int[][] uses)
    {
        var seed = uncovered.Min;
        var row = Enumerable.Repeat(-1, sizes.Count).ToArray();
        (row[seed.F], row[seed.G]) = (seed.L, seed.M);
        for (var f = 0; f < row.Length; f++)
        {
            if (row[f] < 0)
            {
                var factor = f;
                row[f] = Enumerable.Range(0, sizes[f]).OrderByDescending(l => Covered(row, factor, l, uncovered)).ThenBy(l => uses[factor][l]).ThenBy(static l => l).First();
            }
        }

        return row;
    }

    private static int Covered(int[] row, int factor, int level, SortedSet<(int F, int L, int G, int M)> uncovered) =>
        Enumerable.Range(0, row.Length).Count(g => row[g] >= 0 && g != factor && uncovered.Contains(g < factor ? (g, row[g], factor, level) : (factor, level, g, row[g])));
}
