using System.Collections.Immutable;

namespace Aioros.Hosting;

/// <summary>How many pages the engine keeps mounted ahead of the posts that leave the plan (<see cref="AiorosHost.PremountSetting"/>).</summary>
internal sealed record PremountSettings(int PerPage, int Most, long HeapBytes, ImmutableDictionary<string, int> Pages)
{
    public const int MostDefault = 16;

    public const long HeapMiBDefault = 512;
}
