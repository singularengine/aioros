namespace Aioros.Targets.Desktop.Design;

/// <summary>
/// Ends a renderer's app when its channel turns idle or a tool asks it to: the check runs where <paramref name="post"/>
/// runs it, on the UI thread that owns the channel's connections, so a tool admitted between the last one leaving and the
/// check keeps the renderer up.
/// </summary>
public static class RendererLifetime
{
    public static void ShutDownWhenIdle(RendererChannel channel, Action<Action> post, Action shutdown)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(shutdown);
        channel.Idle += (_, _) => post(() =>
        {
            if (channel.Connections == 0)
            {
                shutdown();
            }
        });
        channel.ShutdownRequested += (_, _) => post(shutdown);
    }
}
