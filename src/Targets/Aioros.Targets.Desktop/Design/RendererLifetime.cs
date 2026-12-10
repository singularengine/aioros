namespace Aioros.Targets.Desktop.Design;

public static class RendererLifetime
{
    public static void ShutDownWhenIdle(RendererChannel channel, Action<Action> post, Action shutdown) => _ = (channel, post, shutdown);
}
