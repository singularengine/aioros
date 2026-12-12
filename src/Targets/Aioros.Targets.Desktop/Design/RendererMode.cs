using System.Globalization;
using System.Text.Json.Nodes;

namespace Aioros.Targets.Desktop.Design;

/// <summary>A desktop app run as a renderer for a design tool: its renderer behind a control channel, announced on one line.</summary>
public static class RendererMode
{
    public const string TokenVariable = "AIOROS_RENDERER_TOKEN";

    public const string PortVariable = "AIOROS_RENDERER_PORT";

    public const string Listening = "Renderer listening on: ";

    /// <summary>Starts the app's renderer behind its channel on a loopback port (<c>0</c> for a free one) and writes the line that names it.</summary>
    public static async Task<RendererChannel> StartAsync(RendererApp app, IFrameClock clock, string token, int port, TextWriter output, Func<Func<Task<JsonObject>>, Task<JsonObject>> onUi, CancellationToken cancellationToken, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        var renderer = new NativeRenderer(app, clock);
        var channel = await RendererChannel.StartAsync(renderer, token, port, onUi, cancellationToken, time);
        _ = RendererCodeEdits.FollowAsync(HotReload.DesktopCodeUpdates.Updates, renderer, onUi, cancellationToken);
        await output.WriteLineAsync((Listening + "127.0.0.1:" + channel.Port.ToString(CultureInfo.InvariantCulture)).AsMemory(), cancellationToken);
        await output.FlushAsync(cancellationToken);
        return channel;
    }

    /// <summary>
    /// A new folder for a renderer's rings, readable by its user only: under the user's runtime folder where the system
    /// has one (<c>XDG_RUNTIME_DIR</c>, memory-backed and private on Linux), in the temporary folder otherwise.
    /// </summary>
    public static string FramesDirectory()
    {
        if (!OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } runtime && Directory.Exists(runtime))
        {
            var folder = Path.Combine(runtime, "aioros-frames-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            return folder;
        }

        return Directory.CreateTempSubdirectory("aioros-frames-").FullName;
    }
}
