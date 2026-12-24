namespace Aioros.Runtime.Rendering;

/// <summary>
/// The page engine's queue of requests' jobs on its thread, whose draining a live stream awaits before it renders, so the
/// changes the requests queued with it make (other visitors' posts) reach its connection in one push, as React batches
/// the updates queued within one task into one render.
/// </summary>
public interface IEngineDrain
{
    /// <summary>Completes once no request's job waits on the engine's thread, before its background work runs.</summary>
    ValueTask DrainedAsync(CancellationToken cancellationToken);
}
