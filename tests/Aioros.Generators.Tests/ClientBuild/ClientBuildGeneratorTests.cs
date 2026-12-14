using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using Aioros.Generators.ClientBuild;
using Aioros.Generators.Tests.Functions;
using Aioros.Generators.Tests.Pages;
using Aioros.Pages;
using Aioros.Runtime.Functions;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.ClientBuild;

public sealed class ClientBuildGeneratorTests
{
    private const string Client = """
        using System.Threading.Tasks;
        namespace App.Models;
        public sealed record OrderSummary(int Count, string Title);
        public sealed class OrdersModel(OrderSummary data) { public OrderSummary Data { get; } = data; }
        [Aioros.Functions.ServerFunctions("orders")]
        public interface IOrders { Task<int> CountAsync(string status); }
        """;

    private const string Loader = """
        using System.Threading;
        using System.Threading.Tasks;
        using Aioros.Pages;
        using App.Models;
        namespace App.Loaders;
        public sealed class OrdersLoader(Backend.Database database) : ILoader<OrderSummary>
        {
            public ValueTask<LoaderResult<OrderSummary>> LoadAsync(PageRequest request, CancellationToken cancellationToken) =>
                ValueTask.FromResult<LoaderResult<OrderSummary>>(new OrderSummary(database.Count("LOADER_SECRET_QUERY"), "Orders"));
        }
        """;

    private const string Implementation = """
        using System.Threading.Tasks;
        using Microsoft.AspNetCore.Authorization;
        namespace App.Server;
        [Authorize(Roles = "Staff")]
        public sealed class Orders(Backend.Database database) : App.Models.IOrders
        {
            public Task<int> CountAsync(string status) => Task.FromResult(database.Count("FUNCTION_SECRET_QUERY" + status));
        }
        """;

    private const string Registration = """
        public static class Setup
        {
            public static void Compose(Aioros.Hosting.Builder builder) =>
                Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<App.Models.IOrders, App.Server.Orders>(builder, "orders");
        }
        """;

    private static readonly string[] ServerPaths = ["Program.Server.cs", "Pages/Page.Loader.cs", "Server/Startup.cs", "Server/Setup/Startup.cs"];

    private static readonly string[] Twice = ["AIOROS048", "AIOROS048"];

    private const string Backend = "namespace Backend; public sealed class Database { public int Count(string query) => query.Length; }";

    private const string HostRole = """
        namespace Microsoft.AspNetCore.Builder
        {
            public static class AiorosHostRole
            {
                public static Aioros.Hosting.Builder Server(this Aioros.Hosting.Builder builder, System.Action<object> configure) => builder;
            }
        }
        """;

    [Fact]
    [Trait("AC", "CLIENT-03")]
    public void ContractsAreTheSameInTheServerAndTheClientBuild()
    {
        var server = App(client: false).Run();
        var client = App(client: true).Run();

        var serverPage = Assert.Single(server.Pages(out var serverAssembly));
        var clientPage = Assert.Single(client.Pages(out var clientAssembly));

        Assert.Empty(server.Diagnostics);
        Assert.Empty(client.Diagnostics);
        Assert.Equal(serverPage.DataContract, clientPage.DataContract);
        Assert.Equal(Group(serverAssembly).Contract, Group(clientAssembly).Contract);
    }

    [Fact]
    [Trait("AC", "CLIENT-04")]
    public async Task ALoaderOfAClientBuildIsAStubThatNamesNoServerTypeAsync()
    {
        var client = App(client: true).Run();
        var loader = Assert.Single(client.Pages(out _)).Loader!;
        var generated = string.Join("\n", client.Sources);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(async () => await loader.LoadAsync(new Services(), PageRequest.For("/"), TestContext.Current.CancellationToken));
        var data = loader.Read!(System.Text.Json.JsonElement.Parse("""{"count":3,"title":"Orders"}"""));
        var model = loader.CreateModel(new Services(), data);

        Assert.Empty(client.Diagnostics);
        Assert.Contains("runs on the server", refused.Message, StringComparison.Ordinal);
        Assert.NotNull(loader.Write);
        Assert.Equal("App.Models.OrdersModel", model!.GetType().FullName);
        Assert.Equal(data, model.GetType().GetProperty("Data")!.GetValue(model));
        Assert.DoesNotContain("OrdersLoader", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("Backend", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("LOADER_SECRET_QUERY", generated, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "CLIENT-05")]
    public void AFunctionRegisteredInAServerFileGetsItsClientInTheClientBuild()
    {
        var client = App(client: true).Run();
        var server = App(client: false).Run();
        var assembly = client.Load();
        var generated = string.Join("\n", client.Sources);

        var group = Assert.Single((ImmutableArray<ServerFunctionGroup>)assembly.GetType("Aioros.Generated.AiorosFunctions")!.GetProperty("All")!.GetValue(null)!);
        var route = Assert.Single(group.Routes);

        Assert.Empty(client.Diagnostics);
        Assert.Equal(("orders", "count"), (group.Group, route.Name));
        Assert.Empty(route.Access);
        Assert.False(route.Anonymous);
        Assert.DoesNotContain("Staff", generated, StringComparison.Ordinal);
        Assert.Equal([new ServerFunctionAccess(null, "Staff")], Assert.Single(Group(server.Load()).Routes).Access);
        Assert.NotNull(group.Client(new HttpClient()));
        Assert.Null(group.InProcess);
        Assert.NotNull(Group(server.Load()).InProcess);
        Assert.DoesNotContain("App.Server", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("OrdersInProcess", generated, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "CLIENT-06")]
    public void ProblemsInServerFilesAreReportedByTheServerBuildOnly()
    {
        var open = Implementation.Replace("[Authorize(Roles = \"Staff\")]", string.Empty, StringComparison.Ordinal);

        var server = App(client: false, implementation: open).Run();
        var client = App(client: true, implementation: open).Run();

        var reported = Assert.Single(server.Diagnostics);
        Assert.Equal(("AIOROS046", "/app/Server/Orders.cs"), (reported.Id, reported.Location.SourceTree!.FilePath));
        Assert.Empty(client.Diagnostics);
        Assert.Empty(Assert.Single(Group(client.Load()).Routes).Access);
    }

    [Fact]
    [Trait("AC", "CLIENT-07")]
    public async Task ServerCodeInAClientFileIsReportedAsync()
    {
        const string Program = """
            public static class Startup
            {
                public static void Compose(Aioros.Hosting.Builder builder)
                {
                    Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<App.Models.IOrders, App.Server.Orders>(builder);
                    Microsoft.AspNetCore.Builder.AiorosHostRole.Server(builder, services => { });
                }
            }
            """;
        var analyzer = new ServerRegistrationAnalyzer();
        Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string path, bool transitional = false)
        {
            var harness = new GeneratorHarness().Source(ServerFunctionGeneratorTests.Hosting).Source(HostRole).Source(Client).Source(Backend).Source(Implementation, "Server/Orders.cs").Source(Program, path);
            return (transitional ? harness.Property("AiorosClient", "false") : harness).AnalyzeAsync(analyzer);
        }

        var refused = await AnalyzeAsync("Program.cs");
        var warned = await AnalyzeAsync("Program.cs", transitional: true);
        var allowed = ServerPaths.Select(path => AnalyzeAsync(path));

        Assert.Equal(Twice, refused.Select(diagnostic => diagnostic.Id));
        Assert.All(refused, diagnostic => Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity));
        Assert.All(warned, diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Equal(2, warned.Length);
        Assert.Equal(
            "'AddServerFunction<IOrders, Orders>(...)' is in client code, so the installed client would carry it; move it into AiorosApplication.Server(builder) in a server file (Program.Server.cs, a *.Server.cs file or the Server/ folder), which the client is built without",
            refused[0].GetMessage(CultureInfo.InvariantCulture));
        Assert.StartsWith("'builder.Server(...)' is in client code", refused[1].GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.All(await Task.WhenAll(allowed), diagnostics => Assert.Empty(diagnostics));
    }

    private static GeneratorHarness App(bool client, string implementation = Implementation)
    {
        var harness = new GeneratorHarness()
            .Source(ServerFunctionGeneratorTests.Hosting)
            .Source(Client)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "OrdersModel");
        (string Path, string Code)[] server = [("Pages/Page.Loader.cs", Loader), ("Server/Orders.cs", implementation), ("Program.Server.cs", Registration)];
        foreach (var (path, code) in server)
        {
            harness = client ? harness.ServerSource(path, code) : harness.Source(code, path);
        }

        return client ? harness : harness.Library("Backend", Backend);
    }

    private static ServerFunctionGroup Group(Assembly assembly) =>
        (ServerFunctionGroup)assembly.GetType("App.Models.OrdersFunctions")!.GetProperty("Group")!.GetValue(null)!;
}
