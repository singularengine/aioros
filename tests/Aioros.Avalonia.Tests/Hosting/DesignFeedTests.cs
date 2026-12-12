using System.Net;
using System.Text;
using System.Text.Json;
using Aioros.Avalonia.Hosting;
using Aioros.Development;
using Aioros.Events;
using Aioros.Pages;
using Aioros.Runtime.Design;
using Aioros.Runtime.Events;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Development;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class DesignFeedTests(EngineFixture fixture)
{
    private const string Token = "0123456789abcdef";

    private const string Head = "<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">\n";

    private static string Page(string text) => Head + "  <TextBlock Text=\"" + text + "\" />\n</UserControl>";

    [Fact]
    [Trait("AC", "DESIGN-01")]
    public async Task APushedSourceIsShownWithoutSavingItAsync()
    {
        const string Source = "Pages/DesignPushed/Page.axaml";
        await using var design = await DesignApp.StartAsync(fixture, Source);
        var file = await design.WriteAsync(Source, Page("on disk"));
        await using var reloads = design.Bus.SubscribeAsync<XamlReloaded>(design.Stop.Token).GetAsyncEnumerator(design.Stop.Token);

        var (status, answer) = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", Source), ("xaml", Page("pushed"))));
        Assert.Equal(200, status);
        await reloads.MoveNextAsync();
        var rendered = EngineFixture.Body(await fixture.RenderAsync(EngineFixture.Page("DesignPushed"), "light"));
        var (_, styled) = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", Source), ("xaml", Head + "  <UserControl.Styles><Style Selector=\"TextBlock\"><Setter Property=\"FontSize\" Value=\"20\" /></Style></UserControl.Styles>\n  <TextBlock Text=\"styled\" />\n</UserControl>")));

        Assert.True(answer.GetProperty("applied").GetBoolean());
        Assert.Equal(JsonValueKind.Null, answer.GetProperty("error").ValueKind);
        Assert.False(answer.GetProperty("restyled").GetBoolean());
        Assert.Equal(Source, reloads.Current.Source);
        Assert.Contains("pushed", rendered, StringComparison.Ordinal);
        Assert.Equal(Page("on disk"), await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken));
        Assert.True(styled.GetProperty("restyled").GetBoolean());
    }

    [Fact]
    [Trait("AC", "DESIGN-02")]
    public async Task APushedSourceThatFailsKeepsTheLastTextAndSaysWhereAsync()
    {
        const string Source = "Pages/DesignFailed/Page.axaml";
        await using var design = await DesignApp.StartAsync(fixture, Source);
        await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", Source), ("xaml", Page("valid"))));
        await using var failures = design.Bus.SubscribeAsync<XamlReloadFailed>(design.Stop.Token).GetAsyncEnumerator(design.Stop.Token);

        var (status, answer) = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", Source), ("xaml", Head + "  <TextBlock Text=\"broken\">\n")));
        Assert.Equal(200, status);
        await failures.MoveNextAsync();
        var rendered = EngineFixture.Body(await fixture.RenderAsync(EngineFixture.Page("DesignFailed"), "light"));

        Assert.False(answer.GetProperty("applied").GetBoolean());
        var error = answer.GetProperty("error");
        Assert.False(string.IsNullOrEmpty(error.GetProperty("message").GetString()));
        Assert.Equal((3, 1), (error.GetProperty("line").GetInt32(), error.GetProperty("column").GetInt32()));
        Assert.Equal((Source, 3, 1), (failures.Current.Source, failures.Current.Line, failures.Current.Column));
        Assert.Contains("valid", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("broken", rendered, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "DESIGN-03")]
    public async Task OnlyLiveSourcesArePushedAndOnlyInsideTheProjectAsync()
    {
        await using var design = await DesignApp.StartAsync(fixture, "Pages/DesignLive/Page.axaml");
        var styles = "<Styles xmlns=\"https://github.com/avaloniaui\"><Style Selector=\"TextBlock\" /></Styles>";

        var notLive = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", "Styles/Theme.axaml"), ("xaml", styles)));
        var component = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", "Components/Card.axaml"), ("xaml", Page("card"))));
        var parent = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", "../Outside.axaml"), ("xaml", Page("out"))));
        var rooted = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", "/etc/Outside.axaml"), ("xaml", Page("out"))));
        var noText = await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", "Pages/DesignLive/Page.axaml")));
        var noSource = await design.PostAsync(DesignEndpoints.XamlPath, Json(("xaml", Page("x"))));

        Assert.Equal((422, "not-live-yet"), (notLive.Status, notLive.Answer.GetProperty("code").GetString()));
        Assert.Equal((422, "not-live-yet"), (component.Status, component.Answer.GetProperty("code").GetString()));
        Assert.Equal((422, "outside-project"), (parent.Status, parent.Answer.GetProperty("code").GetString()));
        Assert.Equal((422, "outside-project"), (rooted.Status, rooted.Answer.GetProperty("code").GetString()));
        Assert.Equal((400, 400), (noText.Status, noSource.Status));
        Assert.False(fixture.Sources.IsCurrent("Styles/Theme.axaml", styles));
        Assert.False(fixture.Sources.IsCurrent("Components/Card.axaml", Page("card")));
        Assert.False(fixture.Sources.IsCurrent("../Outside.axaml", Page("out")));
    }

    [Fact]
    [Trait("AC", "DESIGN-04")]
    public async Task RevertingShowsTheFilesTextOnDiskAsync()
    {
        const string Source = "Pages/DesignReverted/Page.axaml";
        await using var design = await DesignApp.StartAsync(fixture, Source);
        await design.WriteAsync(Source, Page("saved by hand"));
        await design.PostAsync(DesignEndpoints.XamlPath, Json(("source", Source), ("xaml", Page("draft"))));

        var (status, answer) = await design.PostAsync(DesignEndpoints.RevertPath, Json(("source", Source)));
        var rendered = EngineFixture.Body(await fixture.RenderAsync(EngineFixture.Page("DesignReverted"), "light"));
        var missing = await design.PostAsync(DesignEndpoints.RevertPath, Json(("source", "Pages/DesignMissing/Page.axaml")));
        var outside = await design.PostAsync(DesignEndpoints.RevertPath, Json(("source", "../Outside.axaml")));

        Assert.Equal(200, status);
        Assert.True(answer.GetProperty("applied").GetBoolean());
        Assert.Contains("saved by hand", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("draft", rendered, StringComparison.Ordinal);
        Assert.Equal((404, "unknown-source"), (missing.Status, missing.Answer.GetProperty("code").GetString()));
        Assert.Equal((422, "outside-project"), (outside.Status, outside.Answer.GetProperty("code").GetString()));
    }

    private static string Json(params (string Name, string Value)[] fields)
    {
        var body = new System.Text.Json.Nodes.JsonObject();
        foreach (var (name, value) in fields)
        {
            body[name] = value;
        }

        return body.ToJsonString();
    }

    private sealed class DesignApp : IAsyncDisposable
    {
        private DesignApp(WebApplication app, EventBus bus, DirectoryInfo project)
        {
            App = app;
            Bus = bus;
            Project = project;
        }

        public WebApplication App { get; }

        public EventBus Bus { get; }

        public DirectoryInfo Project { get; }

        public CancellationTokenSource Stop { get; } = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        public static async Task<DesignApp> StartAsync(EngineFixture fixture, string live)
        {
            var project = Directory.CreateTempSubdirectory("aioros-design-");
            var bus = new EventBus();
            var feed = new DesignFeed(() => ValueTask.FromResult(fixture.Engine), bus, new HashSet<string>(StringComparer.Ordinal) { live }, project.FullName);
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddAiorosPages(new SsrOptions { Development = true, DevelopmentToken = Token })
                .AddSingleton<IPageEngine>(fixture.Engine)
                .AddSingleton<IEventBus>(bus)
                .AddSingleton<IDesignFeed>(feed);
            var app = builder.Build();
            app.MapAiorosPages([EngineFixture.Page("DesignHome")]);
            await app.StartAsync(TestContext.Current.CancellationToken);
            return new DesignApp(app, bus, project);
        }

        public async Task<string> WriteAsync(string source, string xaml)
        {
            var path = Path.Combine(Project.FullName, source);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, xaml, TestContext.Current.CancellationToken);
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
            Project.Delete(recursive: true);
        }
    }
}
