using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Aioros.DevTools.Pages;
using Aioros.DevTools.Protocol;

namespace Aioros.DevTools.Tests;

/// <summary>
/// Chromium's side of a connection whose loops are not started: the test hands it messages as Chromium would send them,
/// and reads what the connection queued to write.
/// </summary>
internal sealed class Wire : IAsyncDisposable
{
    private Wire(DevToolsConnection connection) => Connection = connection;

    public DevToolsConnection Connection { get; }

    /// <summary>A browser's connection, not started.</summary>
    public static Wire Browser() => new(new DevToolsConnection(WebSocket.CreateFromStream(Stream.Null, new WebSocketCreationOptions()), ownsPage: false));

    /// <summary>The commands queued since the last call, as JSON.</summary>
    public IReadOnlyList<JsonElement> Written()
    {
        var written = new List<JsonElement>();
        while (Connection.Outgoing.TryRead(out var message))
        {
            written.Add(JsonDocument.Parse(message.Buffer.AsMemory(0, message.Length)).RootElement.Clone());
        }

        return written;
    }

    /// <summary>The next command the connection queues, as JSON.</summary>
    public async Task<JsonElement> NextAsync()
    {
        var message = await Connection.Outgoing.ReadAsync(Browsers.Cancel);
        return JsonDocument.Parse(message.Buffer.AsMemory(0, message.Length)).RootElement.Clone();
    }

    public void Fail(JsonElement command) =>
        Send($$$"""{"id":{{{command.GetProperty("id").GetInt32()}}},"error":{"code":-32000,"message":"The command failed."}}""");

    public void Send(string json) => Connection.Receive(Encoding.UTF8.GetBytes(json));

    public void Answer(JsonElement command, string result = "{}") =>
        Send($$"""{"id":{{command.GetProperty("id").GetInt32()}},"result":{{result}}}""");

    public static string Frame(string session, int frame, byte[] jpeg, int width = 400, int height = 300) =>
        $$"""{"method":"Page.screencastFrame","params":{"data":"{{Convert.ToBase64String(jpeg)}}","metadata":{"offsetTop":0,"pageScaleFactor":1,"deviceWidth":{{width}},"deviceHeight":{{height}},"scrollOffsetX":0,"scrollOffsetY":0,"timestamp":1765300000.5},"sessionId":{{frame}}},"sessionId":"{{session}}"}""";

    public ValueTask DisposeAsync() => Connection.DisposeAsync();
}

/// <summary>A sink that keeps every frame's bytes and metadata, and runs a check while it holds each frame.</summary>
internal sealed class Frames(Action<byte[]>? during = null) : IScreencastSink
{
    public List<(byte[] Jpeg, ScreencastMetadata Metadata)> Received { get; } = [];

    public void Frame(ReadOnlySpan<byte> jpeg, ScreencastMetadata metadata)
    {
        var copy = jpeg.ToArray();
        during?.Invoke(copy);
        Received.Add((copy, metadata));
    }
}
