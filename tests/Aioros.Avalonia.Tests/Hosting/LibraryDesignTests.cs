using System.Net;
using System.Text;
using System.Text.Json;
using Aioros.Avalonia.Hosting;
using Aioros.Development;
using Aioros.Events;
using Aioros.Markup.Library;
using Aioros.Runtime.Design;
using Aioros.Runtime.Events;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Development;
using Aioros.Targets.Ssr.Hosting;
using Avalonia.LogicalTree;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class LibraryDesignTests(EngineFixture fixture)
{
    private const string Token = "0123456789abcdef";

    private const string Source = "../Library/Panel.axaml";

    private static string Control(string text) =>
        "<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"\n" +
        "             x:Class=\"Aioros.Markup.Library.Panel\">\n" +
        "  <TextBlock x:Name=\"Caption\" Text=\"" + text + "\" />\n</UserControl>";

    private static string Placing(int count) =>
        "<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:l=\"using:Aioros.Markup.Library\">\n  <StackPanel>\n" +
        string.Concat(Enumerable.Repeat("    <l:Panel />\n", count)) + "  </StackPanel>\n</UserControl>";

    [Fact]
    [Trait("AC", "DESIGN-27")]
    public async Task APushedLibraryControlIsShownWhereverItIsPlacedAsync()
    {
        await using var design = await LibraryApp.StartAsync(fixture, "LibraryTwice", "LibraryOnce", "LibraryLater");
        await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", "Pages/LibraryTwice/Page.axaml"), ("xaml", Placing(2))));
        await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", "Pages/LibraryOnce/Page.axaml"), ("xaml", Placing(1))));
        var file = await design.WriteLibraryAsync("Panel.axaml", Control("panel on disk"));
        await using var reloads = design.Bus.SubscribeAsync<XamlReloaded>(design.Stop.Token).GetAsyncEnumerator(design.Stop.Token);

        var (status, answer) = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", Source), ("xaml", Control("panel pushed"))));
        Assert.Equal(200, status);
        Assert.True(answer.GetProperty("applied").GetBoolean());
        await reloads.MoveNextAsync();
        await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", "Pages/LibraryLater/Page.axaml"), ("xaml", Placing(1))));
        var twice = EngineFixture.Body(await fixture.RenderAsync(EngineFixture.Page("LibraryTwice"), "light"));
        var once = EngineFixture.Body(await fixture.RenderAsync(EngineFixture.Page("LibraryOnce"), "light"));
        var later = EngineFixture.Body(await fixture.RenderAsync(EngineFixture.Page("LibraryLater"), "light"));
        string? named = null;
        await fixture.Engine.InvokeAsync(() => named = fixture.Sources.Load("Pages/LibraryOnce/Page.axaml").GetLogicalDescendants().OfType<Panel>().Single().Named?.Text, TestContext.Current.CancellationToken);

        Assert.Equal(Source, reloads.Current.Source);
        Assert.Equal(2, Count(twice, "panel pushed"));
        Assert.Equal(1, Count(once, "panel pushed"));
        Assert.Equal(1, Count(later, "panel pushed"));
        Assert.DoesNotContain("panel as compiled", twice + once + later, StringComparison.Ordinal);
        Assert.Equal("panel pushed", named);
        Assert.Equal(Control("panel on disk"), await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("AC", "DESIGN-28")]
    public async Task APushedLibraryControlThatFailsSaysWhereAndKeepsItsLastTextAsync()
    {
        await using var design = await LibraryApp.StartAsync(fixture, "LibraryFailed");
        await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", "Pages/LibraryFailed/Page.axaml"), ("xaml", Placing(1))));
        await design.WriteLibraryAsync("Panel.axaml", Control("panel on disk"));
        await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", Source), ("xaml", Control("panel valid"))));
        await using var failures = design.Bus.SubscribeAsync<XamlReloadFailed>(design.Stop.Token).GetAsyncEnumerator(design.Stop.Token);

        var (status, broken) = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", Source), ("xaml", Control("panel broken").Replace(" />\n</UserControl>", ">\n", StringComparison.Ordinal))));
        Assert.Equal(200, status);
        await failures.MoveNextAsync();
        var (_, unresolved) = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", Source), ("xaml", Control("panel unresolved").Replace("Text=", "Unknown=\"1\" Text=", StringComparison.Ordinal))));
        var rendered = EngineFixture.Body(await fixture.RenderAsync(EngineFixture.Page("LibraryFailed"), "light"));

        Assert.False(broken.GetProperty("applied").GetBoolean());
        Assert.Equal((4, 1), (broken.GetProperty("error").GetProperty("line").GetInt32(), broken.GetProperty("error").GetProperty("column").GetInt32()));
        Assert.Equal((Source, 4, 1), (failures.Current.Source, failures.Current.Line, failures.Current.Column));
        Assert.False(unresolved.GetProperty("applied").GetBoolean());
        Assert.Equal(3, unresolved.GetProperty("error").GetProperty("line").GetInt32());
        Assert.Contains("panel valid", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("panel broken", rendered, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "DESIGN-29")]
    public async Task OnlyControlsOfReferencedProjectsArePushedAsync()
    {
        await using var design = await LibraryApp.StartAsync(fixture, "LibraryRefused");
        await design.WriteLibraryAsync("Theme.axaml", "<ResourceDictionary xmlns=\"https://github.com/avaloniaui\" />");
        await design.WriteAsync("Other/Other.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        await design.WriteAsync("Other/Panel.axaml", Control("other"));

        var unreferenced = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", "../Other/Panel.axaml"), ("xaml", Control("other pushed"))));
        var dictionary = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", "../Library/Theme.axaml"), ("xaml", "<ResourceDictionary xmlns=\"https://github.com/avaloniaui\" />")));

        Assert.Equal((422, "outside-project"), (unreferenced.Status, unreferenced.Answer.GetProperty("code").GetString()));
        Assert.Equal((422, "not-live-yet"), (dictionary.Status, dictionary.Answer.GetProperty("code").GetString()));
    }

    [Fact]
    [Trait("AC", "DESIGN-30")]
    public async Task RevertingALibraryControlShowsItsFileOnDiskAsync()
    {
        await using var design = await LibraryApp.StartAsync(fixture, "LibraryReverted");
        await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", "Pages/LibraryReverted/Page.axaml"), ("xaml", Placing(1))));
        await design.WriteLibraryAsync("Panel.axaml", Control("panel saved"));
        await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", Source), ("xaml", Control("panel draft"))));

        var (status, answer) = await design.PostAsync(DesignEndpoints.RevertPath, Json(("source", Source)));
        var rendered = EngineFixture.Body(await fixture.RenderAsync(EngineFixture.Page("LibraryReverted"), "light"));

        Assert.Equal(200, status);
        Assert.True(answer.GetProperty("applied").GetBoolean());
        Assert.Contains("panel saved", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("panel draft", rendered, StringComparison.Ordinal);
    }

    private static int Count(string text, string part) => (text.Length - text.Replace(part, string.Empty, StringComparison.Ordinal).Length) / part.Length;

    private static string Json(params (string Name, string Value)[] fields)
    {
        var body = new System.Text.Json.Nodes.JsonObject();
        foreach (var (name, value) in fields)
        {
            body[name] = value;
        }

        return body.ToJsonString();
    }

    private sealed class LibraryApp : IAsyncDisposable
    {
        private LibraryApp(WebApplication app, EventBus bus, DirectoryInfo root)
        {
            App = app;
            Bus = bus;
            Root = root;
        }

        public WebApplication App { get; }

        public EventBus Bus { get; }

        public DirectoryInfo Root { get; }

        public CancellationTokenSource Stop { get; } = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        public static async Task<LibraryApp> StartAsync(EngineFixture fixture, params string[] pages)
        {
            var root = Directory.CreateTempSubdirectory("aioros-library-");
            var project = Path.Combine(root.FullName, "App");
            Directory.CreateDirectory(project);
            Directory.CreateDirectory(Path.Combine(root.FullName, "Library"));
            var token = TestContext.Current.CancellationToken;
            await File.WriteAllTextAsync(Path.Combine(project, "App.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><ProjectReference Include=\"..\\Library\\Library.csproj\" /></ItemGroup></Project>", token);
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "Library", "Library.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><AssemblyName>Aioros.Markup.Library</AssemblyName></PropertyGroup></Project>", token);
            var bus = new EventBus();
            var live = new HashSet<string>(pages.Select(static page => $"Pages/{page}/Page.axaml"), StringComparer.Ordinal);
            var feed = new DesignFeed(() => ValueTask.FromResult(fixture.Engine), bus, live, project);
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddAiorosPages(new SsrOptions { Development = true, DevelopmentToken = Token })
                .AddSingleton<IPageEngine>(fixture.Engine)
                .AddSingleton<IEventBus>(bus)
                .AddSingleton<IDesignFeed>(feed);
            var app = builder.Build();
            app.MapAiorosPages([EngineFixture.Page("DesignHome")]);
            await app.StartAsync(token);
            return new LibraryApp(app, bus, root);
        }

        public Task<string> WriteLibraryAsync(string file, string text) => WriteAsync("Library/" + file, text);

        public async Task<string> WriteAsync(string file, string text)
        {
            var path = Path.Combine(Root.FullName, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text, TestContext.Current.CancellationToken);
            return path;
        }

        public async Task<(int Status, JsonElement Answer)> PostAsync(string path, string json)
        {
            var context = await App.GetTestServer().SendAsync(http =>
            {
                http.Request.Method = "POST";
                http.Request.Path = path;
                http.Request.ContentType = "application/json";
                http.Request.Headers[DevelopmentBuild.TokenHeader] = Token;
                http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(json));
                http.Connection.RemoteIpAddress = IPAddress.Loopback;
                http.Request.Host = new Microsoft.AspNetCore.Http.HostString("localhost");
            }, TestContext.Current.CancellationToken);
            using var reader = new StreamReader(context.Response.Body);
            var text = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
            return (context.Response.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone());
        }

        public async ValueTask DisposeAsync()
        {
            await Stop.CancelAsync();
            await App.DisposeAsync();
            Stop.Dispose();
            Root.Delete(recursive: true);
        }
    }
}
