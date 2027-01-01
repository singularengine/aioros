using System.Collections.Immutable;
using Aioros.Runtime.Caching;

namespace Aioros.Runtime.Pages;

/// <summary>
/// Where a live page shown in the installed app learns which data keys changed: in process from the app's own
/// <see cref="DataVersions"/>, or from the server's <c>/_live</c> stream, which carries only key names, so every read stays
/// an ordinary request (React Router's <c>useRevalidator</c> on a socket message, Turbo 8's refresh signal).
/// </summary>
public interface ILiveKeys
{
    /// <summary>
    /// The invalidations of <paramref name="keys"/> from now until <paramref name="cancellationToken"/> is cancelled; the
    /// watch starts before this returns. From the server, only keys the app's <c>/_data</c> answers sealed for its user
    /// are watched.
    /// </summary>
    IAsyncEnumerable<Invalidation> WatchAsync(ImmutableArray<string> keys, CancellationToken cancellationToken);

    /// <summary>
    /// The invalidations of the keys <paramref name="page"/>'s loaders read (<paramref name="keys"/>, by slot), shown for
    /// <paramref name="request"/>; a source that can carry a view's new answer with its invalidation names the views.
    /// </summary>
    IAsyncEnumerable<Invalidation> WatchAsync(Aioros.Pages.PageDefinition page, Aioros.Pages.PageRequest request, ImmutableArray<ImmutableArray<string>> keys, CancellationToken cancellationToken) =>
        WatchAsync(PageKeys.All(keys), cancellationToken);

    /// <summary>
    /// The source of a host's services: the server's stream when the loaders are remote, reconnecting as
    /// <paramref name="reconnection"/> says, its data versions otherwise.
    /// </summary>
    static ILiveKeys? For(IServiceProvider services, LiveReconnection? reconnection = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.GetService(typeof(ILoaderResults)) switch
        {
            RemoteLoaderResults remote => new RemoteLiveKeys(remote.Http, reconnection, remote),
            null when services.GetService(typeof(DataVersions)) is DataVersions versions => new LocalLiveKeys(versions),
            _ => null,
        };
    }
}

/// <summary>The invalidations of the app's own data versions, for the desktop running the server's services itself.</summary>
public sealed class LocalLiveKeys(DataVersions versions) : ILiveKeys
{
    public IAsyncEnumerable<Invalidation> WatchAsync(ImmutableArray<string> keys, CancellationToken cancellationToken) => versions.WatchAsync(cancellationToken);
}
