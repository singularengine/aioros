using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using Aioros.Mcp.Preview;

namespace Aioros.Cli.Tests.Mcp;

public sealed class NativePreviewTests
{
    private static readonly byte[] Frame = [0x89, 0x50, 0x4E, 0x47, 4, 5, 6];

    [Fact]
    [Trait("AC", "RENDERER-18")]
    public async Task TheNativePreviewShowsPushesOnThePreviewedPathAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var app = await DesignedApp.StartAsync();
        await using var renderer = FakeRenderer.Start();
        var started = new ConcurrentQueue<ProcessStartInfo>();
        var process = new FakeProcess();
        var launch = PreviewLaunch.Development("/usr/share/dotnet/dotnet", DesignedApp.Token, start =>
        {
            started.Enqueue(start);
            process.Write("Building...");
            process.Write("Renderer listening on: 127.0.0.1:" + renderer.Port);
            return process;
        });
        var native = new RendererPreview(app.App, launch, TextWriter.Null);

        var running = await native.StartAsync(cancellation);
        var shown = await native.ShowAsync("Pages/about/Page.axaml", DesignedApp.Page("pushed"), "/about", frame: true, cancellation);
        var broken = await native.ShowAsync("Pages/about/Page.axaml", DesignedApp.Page("broken"), "/about", frame: true, cancellation);
        await native.DisposeAsync();

        var start = Assert.Single(started);
        Assert.Equal(["run", "--project", app.App.Project!, "--", "--desktop"], start.ArgumentList);
        Assert.Equal(("1", DesignedApp.Token, "Development"), (start.Environment["AIOROS_DESKTOP_HEADLESS"], start.Environment["AIOROS_RENDERER_TOKEN"], start.Environment["ASPNETCORE_ENVIRONMENT"]));
        Assert.True(running);
        Assert.Null(shown.Error);
        Assert.Equal(Frame, shown.Png);
        Assert.Equal(("Unexpected end of file.", 2, 7, (byte[]?)null), (broken.Error?.Message, broken.Error?.Line, broken.Error?.Column, broken.Png));
        var opens = renderer.Commands.Where(static command => command["op"]!.GetValue<string>() == "open").ToList();
        Assert.Equal("/about", Assert.Single(opens)["path"]!.GetValue<string>());
        Assert.Equal(["pushed", "broken"], renderer.Commands.Where(static command => command["op"]!.GetValue<string>() == "show").Select(static command => command["xaml"]!.GetValue<string>().Contains("pushed", StringComparison.Ordinal) ? "pushed" : "broken"));
        Assert.Equal((true, false), (process.Stopped, native.Running));
    }

    /// <summary>A renderer's control channel that admits the test token, keeps every command, and answers as a renderer does.</summary>
    private sealed class FakeRenderer : IAsyncDisposable
    {
        private readonly TcpListener _listener;

        private readonly Task _serving;

        private FakeRenderer(TcpListener listener)
        {
            _listener = listener;
            _serving = ServeAsync();
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public ConcurrentQueue<JsonObject> Commands { get; } = new();

        public static FakeRenderer Start()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            return new FakeRenderer(listener);
        }

        public async ValueTask DisposeAsync()
        {
            _listener.Stop();
            await _serving;
        }

        private async Task ServeAsync()
        {
            try
            {
                using var client = await _listener.AcceptTcpClientAsync();
                await using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8);
                var greeting = JsonNode.Parse((await reader.ReadLineAsync())!)!;
                await SendAsync(stream, greeting["token"]?.GetValue<string>() == DesignedApp.Token ? new JsonObject { ["ready"] = true } : new JsonObject { ["refused"] = "token-refused" });
                while (await reader.ReadLineAsync() is { } line)
                {
                    var command = JsonNode.Parse(line)!.AsObject();
                    Commands.Enqueue(command);
                    var answer = new JsonObject { ["id"] = command["id"]!.DeepClone(), ["ok"] = true };
                    switch (command["op"]!.GetValue<string>())
                    {
                        case "open":
                            answer["ring"] = "/dev/shm/preview.frames";
                            break;
                        case "show" when command["xaml"]?.GetValue<string>() is { } xaml && xaml.Contains("broken", StringComparison.Ordinal):
                            answer["error"] = new JsonObject { ["message"] = "Unexpected end of file.", ["line"] = 2, ["column"] = 7 };
                            break;
                        case "capture":
                            answer["png"] = Convert.ToBase64String(Frame);
                            break;
                    }

                    await SendAsync(stream, answer);
                }
            }
            catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException)
            {
            }
        }

        private static async Task SendAsync(NetworkStream stream, JsonObject message) =>
            await stream.WriteAsync(Encoding.UTF8.GetBytes(message.ToJsonString() + "\n"));
    }
}
