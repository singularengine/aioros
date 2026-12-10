using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using Aioros.DevTools.Browser;
using Aioros.Mcp.Editing;
using Aioros.Mcp.Preview;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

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

    [Fact]
    [Trait("AC", "RENDERER-21")]
    public async Task TheToolsRendererUsesTheWorkstationCollectorAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var app = await DesignedApp.StartAsync();
        await using var renderer = FakeRenderer.Start();
        var started = new ConcurrentQueue<ProcessStartInfo>();
        var launch = PreviewLaunch.Development("/usr/share/dotnet/dotnet", DesignedApp.Token, start =>
        {
            started.Enqueue(start);
            var process = new FakeProcess();
            process.Write("Renderer listening on: 127.0.0.1:" + renderer.Port);
            return process;
        });
        await using var native = new RendererPreview(app.App, launch, TextWriter.Null);

        Assert.True(await native.StartAsync(cancellation));

        var start = Assert.Single(started);
        Assert.Equal("0", start.Environment["DOTNET_gcServer"]);
        Assert.False(launch.Environment.ContainsKey("DOTNET_gcServer"));
    }

    [Fact]
    [Trait("AC", "MCP-41")]
    public async Task TheToolsPreviewsLookAtTheAppAsTheDesignUserAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var users = new ConcurrentQueue<string>();
        await using var site = await StartSiteAsync(users);
        var address = new Uri(site.Urls.First());
        var chromium = new ChromiumOptions(Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium");
        await using (var designed = new BrowserFrames(DesignedApp.Token, chromium, "ada; editor"))
        {
            await designed.CaptureAsync(address, "/about", new Frame(320, 240, "light"), cancellation);
        }

        await using (var plain = new BrowserFrames(DesignedApp.Token, chromium))
        {
            await plain.CaptureAsync(address, "/about", new Frame(320, 240, "light"), cancellation);
        }

        var opens = new List<JsonObject>();
        foreach (var user in (string?[])["ada; editor", null])
        {
            await using var app = await DesignedApp.StartAsync();
            await using var renderer = FakeRenderer.Start();
            var launch = PreviewLaunch.Development("/usr/share/dotnet/dotnet", DesignedApp.Token, _ =>
            {
                var process = new FakeProcess();
                process.Write("Renderer listening on: 127.0.0.1:" + renderer.Port);
                return process;
            });
            await using var native = new RendererPreview(app.App, launch, TextWriter.Null, user);
            await native.StartAsync(cancellation);
            await native.ShowAsync("Pages/about/Page.axaml", DesignedApp.Page("pushed"), "/about", frame: true, cancellation);
            opens.Add(renderer.Commands.Single(static command => command["op"]!.GetValue<string>() == "open"));
        }

        Assert.Equal(["ada; editor", ""], users);
        Assert.Equal("ada; editor", opens[0]["user"]?.GetValue<string>());
        Assert.False(opens[1].ContainsKey("user"));
    }

    private static async Task<WebApplication> StartSiteAsync(ConcurrentQueue<string> users)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var site = builder.Build();
        site.Run(async http =>
        {
            if (http.Request.Path == "/about")
            {
                users.Enqueue(http.Request.Headers["X-Aioros-Design-User"].ToString());
                http.Response.ContentType = "text/html; charset=utf-8";
                await http.Response.WriteAsync("<!doctype html><p>about</p>", http.RequestAborted);
                return;
            }

            http.Response.StatusCode = 204;
        });
        await site.StartAsync(TestContext.Current.CancellationToken);
        return site;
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
