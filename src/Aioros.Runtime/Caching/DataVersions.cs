using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace Aioros.Runtime.Caching;

/// <summary>
/// The versions of the app's data keys, which decide whether something kept is still current: a clock that every
/// invalidation advances, and for each invalidated key the clock's value when it was last invalidated. Whatever is kept
/// notes the clock before it starts reading (its stamp) and stays current while none of the keys it read was invalidated
/// after that, as Next.js's <c>revalidateTag</c> marks every entry carrying the tag stale. One immutable state swapped
/// with <see cref="ImmutableInterlocked"/>, so nothing locks; past <see cref="MaxKeys"/> keys the state starts again with
/// everything older than now invalidated, which bounds it. Every invalidation also reaches the watchers
/// (<see cref="WatchAsync"/>), each through a channel of its own, as Phoenix.PubSub delivers a broadcast to each subscribed
/// process: what live pages rerun.
/// </summary>
public sealed partial class DataVersions(ILogger<DataVersions>? logger = null)
{
    /// <summary>How many invalidated keys are remembered before everything kept until then is invalidated at once.</summary>
    public const int MaxKeys = 4096;

    private static readonly ImmutableDictionary<string, long> None = ImmutableDictionary.Create<string, long>(StringComparer.Ordinal);

    private State _state = new(0, 0, None);

    private ImmutableArray<ChannelWriter<(string? Key, long Clock)>> _watchers = [];

    private ImmutableHashSet<string> _reported = ImmutableHashSet.Create<string>(StringComparer.Ordinal);

    /// <summary>How many watchers receive the invalidations now.</summary>
    public int Watchers => _watchers.Length;

    /// <summary>The current clock: the stamp of a read that starts now.</summary>
    public long Clock => Volatile.Read(ref _state).Clock;

    /// <summary>
    /// What tells these versions from those of another process, or of this app before it restarted, whose clocks count
    /// from zero again: drawn at random when the versions are created.
    /// </summary>
    public string Epoch { get; } = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));

    private readonly byte[] _seal = RandomNumberGenerator.GetBytes(32);

    /// <summary>
    /// The stamp of a read that starts now, for whatever carries it outside the process (a page that sends it back when
    /// its stream opens): the <see cref="Epoch"/>, the <see cref="Clock"/> and their seal, 64 bits of HMAC-SHA-256 under a
    /// key the process draws at random, separated by dots, so a stamp this process did not write is never read as one.
    /// </summary>
    public string Stamp => Sealed(Epoch + "." + Clock.ToString(CultureInfo.InvariantCulture));

    private string Sealed(string stamp) => stamp + "." + Convert.ToHexStringLower(HMACSHA256.HashData(_seal, System.Text.Encoding.ASCII.GetBytes(stamp)).AsSpan(0, 8));

    /// <summary>Marks every read of <paramref name="key"/> stamped before now stale.</summary>
    public void Invalidate(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        ImmutableInterlocked.Update(ref _state, static (state, key) =>
        {
            var clock = state.Clock + 1;
            return state.Keys.Count >= MaxKeys ? new State(clock, clock, None) : state with { Clock = clock, Keys = state.Keys.SetItem(key, clock) };
        }, key);
        Publish(key);
    }

    /// <summary>Marks everything stamped before now stale, as after a change whose keys are unknown.</summary>
    public void InvalidateAll()
    {
        ImmutableInterlocked.Update(ref _state, static state => new State(state.Clock + 1, state.Clock + 1, None));
        Publish(null);
    }

    /// <summary>
    /// Watches the invalidations from now until <paramref name="cancellationToken"/> is cancelled, when the watcher is
    /// removed at once and the sequence ends. The watcher is added before this returns, so nothing invalidated after the
    /// call is missed; the keys invalidated while the reader was busy arrive together, in one <see cref="Invalidation"/>.
    /// </summary>
    public IAsyncEnumerable<Invalidation> WatchAsync(CancellationToken cancellationToken)
    {
        var channel = Channel.CreateUnbounded<(string? Key, long Clock)>(new UnboundedChannelOptions { SingleReader = true });
        ImmutableInterlocked.Update(ref _watchers, static (watchers, writer) => watchers.Add(writer), channel.Writer);
        var registration = cancellationToken.Register(static state =>
        {
            var (versions, writer) = ((DataVersions, ChannelWriter<(string? Key, long Clock)>))state!;
            versions.Unwatch(writer);
        }, (this, channel.Writer));
        return ReadAsync(channel, registration, CancellationToken.None);
    }

    private async IAsyncEnumerable<Invalidation> ReadAsync(Channel<(string? Key, long Clock)> channel, CancellationTokenRegistration registration, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        try
        {
            while (await channel.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
            {
                yield return Drain(channel.Reader);
            }
        }
        finally
        {
            await registration.DisposeAsync().ConfigureAwait(false);
            Unwatch(channel.Writer);
        }
    }

    /// <summary>Everything the reader holds, as one invalidation, at the clock of the latest.</summary>
    private static Invalidation Drain(ChannelReader<(string? Key, long Clock)> reader)
    {
        var keys = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        var (all, at) = (false, 0L);
        while (reader.TryRead(out var item))
        {
            (all, at) = (all || item.Key is null, Math.Max(at, item.Clock));
            if (item.Key is not null)
            {
                keys.Add(item.Key);
            }
        }

        return new Invalidation(keys.ToImmutable(), all) { At = at };
    }

    private void Unwatch(ChannelWriter<(string? Key, long Clock)> writer)
    {
        ImmutableInterlocked.Update(ref _watchers, static (watchers, writer) => watchers.Remove(writer), writer);
        writer.TryComplete();
    }

    /// <summary>
    /// Sends the invalidation to the watchers, unless a page's data load made it (<see cref="LoadOrigins"/>): the live
    /// pages it would refresh would load and invalidate again without end, so it is logged once per page and key instead.
    /// </summary>
    private void Publish(string? key)
    {
        if (LoadOrigins.Current is { } page)
        {
            Refused(page, key);
            return;
        }

        var clock = Clock;
        foreach (var watcher in _watchers)
        {
            watcher.TryWrite((key, clock));
        }
    }

    /// <summary>
    /// Whether <paramref name="key"/> itself was invalidated after a read stamped <paramref name="stamp"/>, leaving out what
    /// invalidated everything: an invalidation of every key is known by its watchers' <see cref="Invalidation.All"/>.
    /// </summary>
    public bool Invalidated(long stamp, string key) => Volatile.Read(ref _state).Keys.TryGetValue(key, out var version) && version > stamp;

    /// <summary>Whether a read stamped <paramref name="stamp"/> that read <paramref name="keys"/> is still current.</summary>
    public bool Current(long stamp, ImmutableArray<string> keys)
    {
        var state = Volatile.Read(ref _state);
        if (stamp < state.Floor)
        {
            return false;
        }

        if (keys.IsDefaultOrEmpty || state.Keys.IsEmpty)
        {
            return true;
        }

        foreach (var key in keys)
        {
            if (state.Keys.TryGetValue(key, out var version) && version > stamp)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Whether a read stamped <paramref name="stamp"/> (a <see cref="Stamp"/>) that read <paramref name="keys"/> is still
    /// current: never when the stamp names another epoch, since its clock counted elsewhere, nor when it cannot be read or
    /// its seal is not this process's.
    /// </summary>
    public bool Current(string? stamp, ImmutableArray<string> keys) =>
        stamp is not null && stamp.LastIndexOf('.') is var last and > 0 && stamp.IndexOf('.', StringComparison.Ordinal) is var dot and > 0 && dot < last
        && stamp.AsSpan(0, dot).SequenceEqual(Epoch)
        && long.TryParse(stamp.AsSpan(dot + 1, last - dot - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var clock)
        && CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(Sealed(stamp[..last])), System.Text.Encoding.ASCII.GetBytes(stamp))
        && Current(clock, keys);

    /// <summary>
    /// The seal of <paramref name="key"/> for <paramref name="user"/>: 64 bits of HMAC-SHA-256 under this process's key, as
    /// lowercase hex, which a data answer gives with each key its loaders read so the installed app's live stream may watch
    /// it (<see cref="Opens"/>), as Phoenix Channels authorize a topic on join and SignalR groups are joined by the server.
    /// </summary>
    public string Seal(string user, string key)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(key);
        return Convert.ToHexStringLower(HMACSHA256.HashData(_seal, System.Text.Encoding.UTF8.GetBytes("key\n" + user + "\n" + key)).AsSpan(0, 8));
    }

    /// <summary>Whether <paramref name="seal"/> is this process's <see cref="Seal"/> of <paramref name="key"/> for <paramref name="user"/>, compared in fixed time.</summary>
    public bool Opens(string user, string key, string? seal) =>
        seal is { Length: 16 } && CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(Seal(user, key)), System.Text.Encoding.ASCII.GetBytes(seal));

    private void Refused(string page, string? key)
    {
        if (logger is not null && ImmutableInterlocked.Update(ref _reported, static (reported, entry) => reported.Add(entry), page + " " + key))
        {
            LoadInvalidated(logger, page, key ?? "every key");
        }
    }

    [LoggerMessage(EventId = 1, EventName = "LoadInvalidated", Level = LogLevel.Warning, Message = "{Page} invalidated {Key} while loading its data (in a loader, in Receive or in what they started), so no live page refreshes for it: a refresh would load the page and invalidate again, without end. Call the server function from a command, or declare what it changes with [Invalidates] (an empty [Invalidates] for none).")]
    private static partial void LoadInvalidated(ILogger logger, string page, string key);

    private sealed record State(long Clock, long Floor, ImmutableDictionary<string, long> Keys);
}

/// <summary>
/// The keys invalidated since a watcher last read, or everything (<see cref="All"/>) after a change whose keys are unknown.
/// </summary>
public sealed record Invalidation(ImmutableHashSet<string> Keys, bool All)
{
    /// <summary>The data clock after the latest invalidation it gathers, when it comes from the app's own <see cref="DataVersions"/>.</summary>
    public long? At { get; init; }

    /// <summary>Whether a load that read <paramref name="read"/> is stale after this invalidation.</summary>
    public bool Meets(ImmutableArray<string> read) => All || (!read.IsDefaultOrEmpty && read.Any(Keys.Contains));
}
