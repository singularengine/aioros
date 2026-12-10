using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace Aioros.Targets.Desktop.Design;

/// <summary>Redraws a renderer's open views each time the runtime applies a C# edit to the app, as the desktop window does under <c>dotnet watch</c>.</summary>
public static class RendererCodeEdits
{
    /// <summary>Follows the applied edits until <paramref name="cancellationToken"/> stops it, reloading every open view on the UI thread after each; edits reported while one is shown are shown once.</summary>
    public static async Task FollowAsync(ChannelReader<bool> edits, NativeRenderer renderer, Func<Func<Task<JsonObject>>, Task<JsonObject>> onUi, CancellationToken cancellationToken, Action? redrawn = null)
    {
        ArgumentNullException.ThrowIfNull(edits);
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(onUi);
        try
        {
            while (await edits.WaitToReadAsync(cancellationToken))
            {
                while (edits.TryRead(out _))
                {
                }

                await onUi(async () =>
                {
                    await renderer.ReloadAsync();
                    return [];
                });
                redrawn?.Invoke();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }
}
