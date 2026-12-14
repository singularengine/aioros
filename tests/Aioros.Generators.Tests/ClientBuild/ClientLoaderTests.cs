using System.Collections.Immutable;
using System.Globalization;
using Aioros.Generators.ClientBuild;
using Aioros.Generators.Tests.Pages;
using Aioros.Pages;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.ClientBuild;

public sealed class ClientLoaderTests
{
    private const string Models = """
        namespace App.Models
        {
            public sealed record MachineData(string Host);
            public sealed class MachineModel(MachineData data) { public MachineData Data { get; } = data; }
        }

        namespace App.Views
        {
            public partial class Card { }
        }
        """;

    private const string ClientLoader = """
        using Aioros.Pages;
        using App.Models;
        namespace App.Pages;
        public sealed class MachineLoader
        {
            public LoaderResult<MachineData> Load() => LoaderResult.With(new MachineData("CLIENT_LOADER_HOST"), "Machine");
        }
        """;

    private const string ServerLoader = """
        using Aioros.Pages;
        using App.Models;
        namespace App.Pages;
        public sealed class ServerLoader
        {
            public LoaderResult<MachineData> Load() => LoaderResult.With(new MachineData("server"), "Machine");
        }
        """;

    private const string Desktop = " a:Page.Platforms=\"Desktop\"";

    private const string Remedy = "it does not exist in the installed client. Call it through a server function, or move this code into a server file (*.Server.cs, *.Loader.cs or the Server/ folder).";

    [Fact]
    [Trait("AC", "CLIENT-21")]
    public async Task AClientLoaderIsClientCodeInEveryBuildAsync()
    {
        static GeneratorHarness App() => new GeneratorHarness()
            .Source(Models)
            .Source(ClientLoader, "Pages/Page.Client.Loader.cs")
            .Xaml("Pages/Page.axaml", "<TextBlock />", "MachineModel", Desktop);
        var client = App().Property("AiorosClientBuild", "true").Run();
        var server = App().Run();

        foreach (var result in new[] { client, server })
        {
            var loader = Assert.Single(result.Pages(out _)).Loader!;
            var data = (await loader.LoadAsync(new Services(), PageRequest.For("/"), TestContext.Current.CancellationToken)).Data;
            var model = loader.CreateModel(new Services(), data);

            Assert.Empty(result.Diagnostics);
            Assert.True(loader.Local);
            Assert.Equal("CLIENT_LOADER_HOST", data!.GetType().GetProperty("Host")!.GetValue(data));
            Assert.Same(data, model!.GetType().GetProperty("Data")!.GetValue(model));
        }

        var generated = string.Join("\n", client.Sources);
        Assert.Contains("global::App.Pages.MachineLoader", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("This loader runs on the server", generated, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "CLIENT-22")]
    public void AClientLoaderSitsOnlyBesideAPageTheWebNeverRenders()
    {
        static GeneratorResult Page(string platforms) => new GeneratorHarness()
            .Source(Models)
            .Source(ClientLoader, "Pages/Page.Client.Loader.cs")
            .Xaml("Pages/Page.axaml", "<TextBlock />", "MachineModel", platforms)
            .Run();
        var layout = new GeneratorHarness()
            .Source(Models)
            .Source(ClientLoader, "Pages/Layout.Client.Loader.cs")
            .Source(ServerLoader, "Pages/Layout.Loader.cs")
            .Xaml("Pages/Layout.axaml", "<a:Outlet />", "MachineModel")
            .Xaml("Pages/Page.axaml", "<TextBlock />", extra: Desktop)
            .Run();
        var view = new GeneratorHarness()
            .Source(Models)
            .Source(ClientLoader, "Views/Card.Client.Loader.cs")
            .Xaml("Views/Card.axaml", "<TextBlock />", "MachineModel", " x:Class=\"App.Views.Card\"")
            .Xaml("Pages/Page.axaml", "<v:Card />", extra: Desktop + " xmlns:v=\"using:App.Views\"")
            .Run();

        var everywhere = Page(string.Empty);
        var web = Page(" a:Page.Platforms=\"Web, Desktop\"");

        Assert.All(new[] { everywhere, web }, result =>
        {
            var refused = Assert.Single(result.Diagnostics);
            Assert.Equal(("AIOROS054", DiagnosticSeverity.Error, "/app/Pages/Page.Client.Loader.cs"), (refused.Id, refused.Severity, refused.Location.SourceTree!.FilePath));
            Assert.Equal(
                "'App.Pages.MachineLoader' is a client loader, but 'Pages/Page.axaml' is also rendered on the web, and a client loader runs on the user's machine only; mark the page a:Page.Platforms=\"Desktop\", or rename the file Page.Loader.cs to load its data on the server",
                refused.GetMessage(CultureInfo.InvariantCulture));
        });
        Assert.Equal(
            "'App.Pages.MachineLoader' is a client loader, but 'Pages/Layout.axaml' is a layout, which pages served on the web can share, and a client loader runs on the user's machine only; rename the file Layout.Loader.cs to load its data on the server",
            Assert.Single(layout.Diagnostics, diagnostic => diagnostic.Id.StartsWith("AIOROS05", StringComparison.Ordinal)).GetMessage(CultureInfo.InvariantCulture));
        Assert.Equal(
            "'App.Pages.MachineLoader' is a client loader, but 'Views/Card.axaml' is a view, which pages served on the web can show, and a client loader runs on the user's machine only; rename the file Card.Loader.cs to load its data on the server",
            Assert.Single(view.Diagnostics, diagnostic => diagnostic.Id == "AIOROS054").GetMessage(CultureInfo.InvariantCulture));
        Assert.Empty(Page(Desktop).Diagnostics);
        Assert.Empty(Page(" a:Page.Platforms=\"Desktop, Mobile\"").Diagnostics);
    }

    [Fact]
    [Trait("AC", "CLIENT-23")]
    public async Task APageLoadsItsDataInOnePlaceAsync()
    {
        var both = new GeneratorHarness()
            .Source(Models)
            .Source(ClientLoader, "Pages/Page.Client.Loader.cs")
            .Source(ServerLoader, "Pages/Page.Loader.cs")
            .Xaml("Pages/Page.axaml", "<TextBlock />", "MachineModel", Desktop)
            .Run();
        var client = new GeneratorHarness()
            .Source(Models)
            .Source(ClientLoader, "Pages/Page.Client.Loader.cs")
            .ServerSource("Pages/Page.Loader.cs", ServerLoader)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "MachineModel", Desktop)
            .Run();

        var refused = Assert.Single(both.Diagnostics);
        Assert.Equal(("AIOROS055", DiagnosticSeverity.Error, "/app/Pages/Page.Loader.cs"), (refused.Id, refused.Severity, refused.Location.SourceTree!.FilePath));
        Assert.Equal(
            "'Pages/Page.axaml' has the client loader 'App.Pages.MachineLoader' and the server loader 'App.Pages.ServerLoader'; a page the web never renders loads its data once, so keep Page.Client.Loader.cs and call a server function for what the server holds, or keep Page.Loader.cs alone",
            refused.GetMessage(CultureInfo.InvariantCulture));
        Assert.Empty(client.Diagnostics);
        var loader = Assert.Single(client.Pages(out _)).Loader!;
        var data = (await loader.LoadAsync(new Services(), PageRequest.For("/"), TestContext.Current.CancellationToken)).Data;
        Assert.True(loader.Local);
        Assert.Equal("CLIENT_LOADER_HOST", data!.GetType().GetProperty("Host")!.GetValue(data));
    }

    [Fact]
    [Trait("AC", "CLIENT-31")]
    public void ADesktopOnlyPagesServerLoaderStatesWhoMayReadIt()
    {
        const string Attributes = "namespace Microsoft.AspNetCore.Authorization { public sealed class AuthorizeAttribute : System.Attribute { } public sealed class AllowAnonymousAttribute : System.Attribute { } }";
        static GeneratorHarness Page(string loader, string platforms = Desktop) => new GeneratorHarness()
            .Source(Attributes, "Authorization.cs")
            .Source(Models)
            .Source(loader, "Pages/Page.Loader.cs")
            .Xaml("Pages/Page.axaml", "<TextBlock />", "MachineModel", platforms);
        const string Guard = "[Microsoft.AspNetCore.Authorization.Authorize] public sealed class ServerLoader";
        var open = Page(ServerLoader).Run();
        var guarded = new[]
        {
            Page(ServerLoader.Replace("public sealed class ServerLoader", Guard, StringComparison.Ordinal)),
            Page(ServerLoader.Replace("public sealed class ServerLoader", "[Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class ServerLoader", StringComparison.Ordinal)),
            Page(ServerLoader.Replace("public sealed class ServerLoader", "[Microsoft.AspNetCore.Authorization.Authorize] public abstract class Guarded { } public sealed class ServerLoader : Guarded", StringComparison.Ordinal)),
            Page(ServerLoader, " a:Page.Platforms=\"Web, Desktop\""),
            Page(ServerLoader, string.Empty),
            new GeneratorHarness()
                .Source(Attributes, "Authorization.cs")
                .Source(Models)
                .Source(ServerLoader, "Pages/Page.Loader.cs")
                .Source(ServerLoader.Replace("ServerLoader", "LayoutLoader", StringComparison.Ordinal).Replace("public sealed class LayoutLoader", Guard.Replace("ServerLoader", "LayoutLoader", StringComparison.Ordinal), StringComparison.Ordinal), "Pages/Layout.Loader.cs")
                .Xaml("Pages/Layout.axaml", "<a:Outlet />", "MachineModel")
                .Xaml("Pages/Page.axaml", "<TextBlock />", "MachineModel", Desktop),
            new GeneratorHarness()
                .Source(Models)
                .ServerSource("Pages/Page.Loader.cs", ServerLoader)
                .Xaml("Pages/Page.axaml", "<TextBlock />", "MachineModel", Desktop),
        }.Select(harness => harness.Run()).ToList();

        var warned = Assert.Single(open.Diagnostics);
        Assert.Equal(("AIOROS057", DiagnosticSeverity.Warning, "/app/Pages/Page.Loader.cs"), (warned.Id, warned.Severity, warned.Location.SourceTree!.FilePath));
        Assert.Equal(
            "'App.Pages.ServerLoader' loads the data of 'Pages/Page.axaml', a page the web never renders, yet it answers /_data to anyone who asks, signed in or not, because neither it, its page nor its layouts have an access rule; add [Authorize] to the loader, or [AllowAnonymous] if anyone may read its data (a folder convention in MapAioros protects it too, but the build cannot see one, so state the rule on the loader)",
            warned.GetMessage(CultureInfo.InvariantCulture));
        Assert.All(guarded, result => Assert.Empty(result.Diagnostics));
    }

    [Fact]
    [Trait("AC", "CLIENT-24")]
    public async Task AClientLoaderNeverUsesServerOnlyCodeAsync()
    {
        const string Vault = "namespace App.Server; public sealed class Vault { public static string Secret() => \"s\"; }";
        const string Backend = "namespace Backend; public sealed class Stock { public static int Count() => 1; }";
        const string Leaky = """
            using Aioros.Pages;
            using App.Models;
            namespace App.Pages;
            public sealed class MachineLoader
            {
                public LoaderResult<MachineData> Load() => LoaderResult.With(new MachineData(App.Server.Vault.Secret()), "Machine");
                public int Stock() => Backend.Stock.Count();
            }
            """;
        static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string path, bool transitional = false)
        {
            var harness = new GeneratorHarness()
                .Library("Backend", Backend)
                .Boundary("reference|Backend||Server", "edge||Backend/1.0.0")
                .Source(Models)
                .Source(Vault, "Server/Vault.cs")
                .Source(Leaky, path);
            return [.. (await (transitional ? harness.Property("AiorosClient", "false") : harness).AnalyzeAsync(new BoundaryAnalyzer())).Where(diagnostic => diagnostic.Id != "AIOROS062")];
        }

        var refused = await AnalyzeAsync("Pages/Page.Client.Loader.cs");
        var warned = await AnalyzeAsync("Pages/Page.Client.Loader.cs", transitional: true);
        var allowed = await AnalyzeAsync("Pages/Page.Loader.cs");

        Assert.Equal(
            [
                (6, $"'MachineLoader' uses 'Vault', which is server-only (declared in Server/Vault.cs, a server file); {Remedy}"),
                (7, $"'MachineLoader' uses 'Stock', which is server-only (declared in Backend, referenced with Aioros=\"Server\"); {Remedy}"),
            ],
            refused.Select(diagnostic => (diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.GetMessage(CultureInfo.InvariantCulture))).Order());
        Assert.All(refused, diagnostic => Assert.Equal(("AIOROS049", DiagnosticSeverity.Error), (diagnostic.Id, diagnostic.Severity)));
        Assert.All(warned, diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Equal(warned.Length, refused.Length);
        Assert.Empty(allowed);
    }
}
