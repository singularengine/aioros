using System.Collections.Immutable;
using System.Globalization;
using Aioros.Generators.ClientBuild;
using Aioros.Generators.Tests.Functions;
using Aioros.Generators.Tests.Pages;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.ClientBuild;

public sealed class BoundaryAnalyzerTests
{
    private const string Remedy = "it does not exist in the installed client. Call it through a server function, or move this code into a server file (*.Server.cs, *.Loader.cs or the Server/ folder).";

    private const string LibraryRemedy = "which the installed client would carry; move this code into a server file (the Server/ folder, a *.Server.cs file or Program.Server.cs) and reach it through a server function, or mark the package Aioros=\"Client\" if the installed client really uses it, such as a local SQLite database";

    private const string ContractRemedy = "everything a server function takes or returns reaches the installed client, so use a contract type: a DTO in client code or in a project marked Aioros=\"Contract\"";

    private const string ServerOrders = """
        namespace App.Server;
        public sealed class Orders { public static int Count() => 0; }
        """;

    private const string Catalog = """
        namespace App.Models;
        public sealed partial class Catalog { public string Name => "catalog"; }
        """;

    private const string CatalogServer = """
        namespace App.Models;
        public sealed partial class Catalog { public static int Load() => 1; }
        """;

    private const string OrdersModel = """
        namespace App.Models;
        public sealed class OrdersModel
        {
            private readonly App.Server.Orders? _orders;
            public int Count => App.Server.Orders.Count() + Catalog.Load();
            public Catalog Catalog { get; } = new();
        }
        """;

    private const string EntityFramework = """
        namespace Microsoft.EntityFrameworkCore
        {
            public class DbContext { }
            public class DbSet<T> { }
        }
        """;

    private const string Backend = """
        namespace Backend;
        public sealed class AppDbContext : Microsoft.EntityFrameworkCore.DbContext { }
        public sealed class Stock { public int Count { get; set; } }
        """;

    private const string Humanizer = "namespace Humanizer; public static class Words { }";

    private static readonly string[] ServerPaths = ["Server/OrdersModel.cs", "Models/OrdersModel.Server.cs", "Pages/Page.Loader.cs"];

    private static readonly string[] Leaky = ["reference|Backend||Server", "reference|Helpers||", "edge||Backend/1.0.0", "edge||Helpers/1.0.0", "edge|Helpers/1.0.0|Backend/1.0.0"];

    private static readonly string[] References =
    [
        "reference|Backend||Server",
        "reference|Microsoft.EntityFrameworkCore|Microsoft.EntityFrameworkCore|",
        "reference|Humanizer|Humanizer.Core|",
        "edge||Backend/1.0.0",
        "edge||Humanizer/3.0.0",
        "edge|Backend/1.0.0|Microsoft.EntityFrameworkCore/11.0.0",
        "edge|Backend/1.0.0|Humanizer/3.0.0",
        "edge|Humanizer/3.0.0|Humanizer.Core/3.0.0",
    ];

    [Fact]
    [Trait("AC", "CLIENT-11")]
    public async Task ClientCodeThatUsesAServerFilesCodeIsReportedAsync()
    {
        static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string path, bool transitional = false)
        {
            var harness = new GeneratorHarness().Source(ServerOrders, "Server/Orders.cs").Source(Catalog, "Models/Catalog.cs").Source(CatalogServer, "Models/Catalog.Server.cs").Source(OrdersModel, path);
            return (transitional ? harness.Property("AiorosClient", "false") : harness).AnalyzeAsync(new BoundaryAnalyzer());
        }

        var refused = await AnalyzeAsync("Models/OrdersModel.cs");
        var warned = (await AnalyzeAsync("Models/OrdersModel.cs", transitional: true)).Where(diagnostic => diagnostic.Id != "AIOROS062").ToImmutableArray();
        var allowed = await Task.WhenAll(ServerPaths.Concat(["server/OrdersModel.cs", "Models/OrdersModel.server.cs", "Pages/Page.loader.cs"]).Select(path => AnalyzeAsync(path)));
        var lower = await new GeneratorHarness().Source(ServerOrders, "server/Orders.cs").Source(Catalog, "Models/Catalog.cs").Source(CatalogServer, "Models/Catalog.SERVER.cs").Source(OrdersModel, "Models/OrdersModel.cs").AnalyzeAsync(new BoundaryAnalyzer());

        Assert.Equal(
            [
                (4, $"'OrdersModel' uses 'Orders', which is server-only (declared in Server/Orders.cs, a server file); {Remedy}"),
                (5, $"'OrdersModel' uses 'Catalog.Load', which is server-only (declared in Models/Catalog.Server.cs, a server file); {Remedy}"),
                (5, $"'OrdersModel' uses 'Orders', which is server-only (declared in Server/Orders.cs, a server file); {Remedy}"),
            ],
            refused.Select(diagnostic => (diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.GetMessage(CultureInfo.InvariantCulture))).Order());
        Assert.All(refused, diagnostic => Assert.Equal(("AIOROS049", DiagnosticSeverity.Error, "/app/Models/OrdersModel.cs"), (diagnostic.Id, diagnostic.Severity, diagnostic.Location.GetLineSpan().Path)));
        Assert.Equal(3, warned.Length);
        Assert.All(warned, diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.All(allowed, diagnostics => Assert.Empty(diagnostics));
        Assert.Contains(lower, diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture).Contains("(declared in server/Orders.cs, a server file)", StringComparison.Ordinal));
        Assert.Contains(lower, diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture).Contains("(declared in Models/Catalog.SERVER.cs, a server file)", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "CLIENT-12")]
    public async Task ClientCodeThatUsesAServerReferencesTypesIsReportedAsync()
    {
        const string Users = """
            namespace App.Models;
            public sealed class UsersModel(Backend.AppDbContext database, Microsoft.EntityFrameworkCore.DbContext context, System.Type words = null!)
            {
                public System.Type Words { get; } = typeof(Humanizer.Words);
            }
            """;
        static GeneratorHarness App() => new GeneratorHarness()
            .Library("Microsoft.EntityFrameworkCore", EntityFramework, Libraries.Framework)
            .Library("Humanizer", Humanizer, Libraries.Framework)
            .Library("Backend", Backend, Libraries.FrameworkAndLibraries)
            .Source(Users, "Models/UsersModel.cs");

        var marked = await App().Boundary(References).AnalyzeAsync(new BoundaryAnalyzer());
        var unmarked = await App().AnalyzeAsync(new BoundaryAnalyzer());

        Assert.Equal(
            [
                $"'UsersModel' uses 'AppDbContext', which is server-only (declared in Backend, referenced with Aioros=\"Server\"); {Remedy}",
                $"'UsersModel' uses 'DbContext', which is server-only (from Microsoft.EntityFrameworkCore, which only Backend brings, referenced with Aioros=\"Server\"); {Remedy}",
            ],
            marked.Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)).Order(StringComparer.Ordinal));
        Assert.All(marked, diagnostic => Assert.Equal("AIOROS049", diagnostic.Id));
        Assert.DoesNotContain(unmarked, diagnostic => diagnostic.Id == "AIOROS049");
        Assert.Equal(
            [("AIOROS061", $"'UsersModel' uses 'DbContext' from Entity Framework Core, a server-only library, {LibraryRemedy}")],
            unmarked.Select(diagnostic => (diagnostic.Id, diagnostic.GetMessage(CultureInfo.InvariantCulture))));
    }

    [Fact]
    [Trait("AC", "CLIENT-13")]
    public async Task AClientReferenceThatBringsAServerReferenceIsReportedAsync()
    {
        const string Model = "namespace App.Models; public sealed class StockModel(Backend.Stock stock);";
        static GeneratorHarness App() => new GeneratorHarness()
            .Library("Microsoft.EntityFrameworkCore", EntityFramework, Libraries.Framework)
            .Library("Backend", Backend, Libraries.FrameworkAndLibraries)
            .Source(Model, "Models/StockModel.cs")
            .Boundary(Leaky);

        var refused = await App().AnalyzeAsync(new BoundaryAnalyzer());
        var warned = (await App().Property("AiorosClient", "false").AnalyzeAsync(new BoundaryAnalyzer())).Where(diagnostic => diagnostic.Id != "AIOROS062").ToImmutableArray();

        var leak = Assert.Single(refused, diagnostic => diagnostic.Id == "AIOROS050");
        Assert.Equal(
            "'Backend' is referenced with Aioros=\"Server\", but the client reference 'Helpers' depends on it (Helpers > Backend), so the installed client still carries it; mark 'Helpers' Aioros=\"Server\" too, or remove its dependency on 'Backend'",
            leak.GetMessage(CultureInfo.InvariantCulture));
        Assert.Equal((DiagnosticSeverity.Error, Location.None), (leak.Severity, leak.Location));
        Assert.Single(refused, diagnostic => diagnostic.Id == "AIOROS049");
        Assert.All(warned, diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Equal(2, warned.Length);
    }

    [Fact]
    [Trait("AC", "CLIENT-17")]
    public async Task AServerFunctionExchangesOnlyClientTypesAsync()
    {
        const string Contract = """
            using System.Collections.Generic;
            using System.Threading.Tasks;
            namespace App.Models;
            public sealed record OrderLine(string Title);
            [Aioros.Functions.ServerFunctions("orders")]
            public interface IOrders
            {
                Task<IReadOnlyList<App.Server.Order>> LatestAsync();
                Task CompactAsync(Backend.AppDbContext database);
                Task<OrderLine> LineAsync(int id);
                Task ResetAsync(Microsoft.EntityFrameworkCore.DbContext context);
            }
            public interface IStock { Task<Backend.Stock> FindAsync(int id); }
            """;
        const string Order = "namespace App.Server; public sealed record Order(int Id);";
        const string Audit = """
            namespace App.Server;
            [Aioros.Functions.ServerFunctions("audit")]
            public interface IAudit { System.Threading.Tasks.Task<int> CountAsync(); }
            """;
        const string Registration = """
            namespace App.Server;
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder)
                {
                    Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<App.Models.IStock, Stock>(builder);
                    Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<Shop.Api.IRemote, Remote>(builder);
                }
            }
            public sealed class Stock : App.Models.IStock { public System.Threading.Tasks.Task<Backend.Stock> FindAsync(int id) => throw new System.NotSupportedException(); }
            public sealed class Remote : Shop.Api.IRemote { public System.Threading.Tasks.Task<Backend.Stock> GetAsync() => throw new System.NotSupportedException(); }
            """;
        const string Api = "namespace Shop.Api; public interface IRemote { System.Threading.Tasks.Task<Backend.Stock> GetAsync(); }";
        static GeneratorHarness App() => new GeneratorHarness()
            .Library("Microsoft.EntityFrameworkCore", EntityFramework, Libraries.Framework)
            .Library("Backend", Backend, Libraries.FrameworkAndLibraries)
            .Library("Shop.Api", Api, Libraries.FrameworkAndLibraries)
            .Source(ServerFunctionGeneratorTests.Hosting)
            .Source(Contract, "Models/IOrders.cs").Source(Order, "Server/Order.cs").Source(Audit, "Server/IAudit.cs").Source(Registration, "Program.Server.cs")
            .Boundary("reference|Backend||Server", "reference|Shop.Api||", "edge||Backend/1.0.0", "edge||Shop.Api/1.0.0");

        var contracts = await App().AnalyzeAsync(new ContractAnalyzer());
        var warned = await App().Property("AiorosClient", "false").AnalyzeAsync(new ContractAnalyzer());
        var uses = await App().AnalyzeAsync(new BoundaryAnalyzer());

        Assert.Equal(
            [
                ("IAudit.cs", "'IAudit' is a server function's interface, but it is declared in Server/IAudit.cs, a server file; the installed client calls it, so declare it in client code"),
                ("IOrders.cs", $"'IOrders.CompactAsync' takes 'AppDbContext', which is server-only (declared in Backend, referenced with Aioros=\"Server\"); {ContractRemedy}"),
                ("IOrders.cs", $"'IOrders.LatestAsync' returns 'Order', which is server-only (declared in Server/Order.cs, a server file); {ContractRemedy}"),
                ("IOrders.cs", $"'IOrders.ResetAsync' takes 'DbContext', which is server-only (from Entity Framework Core, a server-only library); {ContractRemedy}"),
                ("IOrders.cs", $"'IStock.FindAsync' returns 'Stock', which is server-only (declared in Backend, referenced with Aioros=\"Server\"); {ContractRemedy}"),
                ("Program.Server.cs", $"'IRemote.GetAsync' returns 'Stock', which is server-only (declared in Backend, referenced with Aioros=\"Server\"); {ContractRemedy}"),
            ],
            contracts.Select(diagnostic => (Path.GetFileName(diagnostic.Location.GetLineSpan().Path), diagnostic.GetMessage(CultureInfo.InvariantCulture))).OrderBy(found => found));
        Assert.All(contracts, diagnostic => Assert.Equal(("AIOROS052", DiagnosticSeverity.Error), (diagnostic.Id, diagnostic.Severity)));
        Assert.All(warned, diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Equal(6, warned.Length);
        Assert.Equal([13], uses.Select(diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1).Distinct());
    }

    [Fact]
    [Trait("AC", "CLIENT-18")]
    public async Task AServerFunctionNeverExchangesAnEntityTheServersDatabaseMapsAsync()
    {
        const string Contract = """
            using System.Collections.Generic;
            using System.Threading.Tasks;
            namespace App.Models;
            public sealed class Customer { public int Id { get; set; } public string PasswordHash { get; set; } = ""; }
            public sealed record CustomerPage(List<Customer> Customers, int Total);
            public sealed record CustomerRow(int Id);
            [Aioros.Functions.ServerFunctions("customers")]
            public interface ICustomers
            {
                Task<Customer> FindAsync(int id);
                Task<CustomerPage> PageAsync(int page);
                Task<IReadOnlyList<CustomerRow>> RowsAsync();
                Task<Shop.Contracts.OrderEnvelope> EnvelopeAsync();
                Task<Shop.Contracts.OrderBox> BoxAsync();
                Task<List<Shop.Contracts.OrderBox>> BoxesAsync();
            }
            """;
        const string Contracts = """
            namespace Shop.Contracts;
            public sealed class Order { public int Id { get; set; } public string Card { get; set; } = ""; }
            public sealed record OrderEnvelope(Order Item, int Count);
            public sealed class OrderBox { public Order? Item { get; set; } }
            """;
        const string Orders = """
            namespace Shop.Backend;
            public sealed class OrdersDb : Microsoft.EntityFrameworkCore.DbContext
            {
                public Microsoft.EntityFrameworkCore.DbSet<Shop.Contracts.Order> Orders { get; } = new();
            }
            """;
        const string Database = """
            namespace App.Server;
            public sealed class ShopDb : Microsoft.EntityFrameworkCore.DbContext
            {
                public Microsoft.EntityFrameworkCore.DbSet<App.Models.Customer> Customers { get; } = new();
            }
            """;

        var diagnostics = await new GeneratorHarness()
            .Library("Microsoft.EntityFrameworkCore", EntityFramework, Libraries.Framework)
            .Library("Shop.Contracts", Contracts, Libraries.Framework)
            .Library("Shop.Backend", Orders, Libraries.FrameworkAndLibraries)
            .Source(ServerFunctionGeneratorTests.Hosting)
            .Source(Contract, "Models/ICustomers.cs").Source(Database, "Server/ShopDb.cs")
            .Boundary("reference|Shop.Backend||Server", "reference|Shop.Contracts||", "edge||Shop.Backend/1.0.0", "edge||Shop.Contracts/1.0.0", "edge|Shop.Backend/1.0.0|Shop.Contracts/1.0.0")
            .AnalyzeAsync(new ContractAnalyzer());

        Assert.Equal(
            [
                "'ICustomers.BoxAsync' returns 'OrderBox', which holds 'Order', an entity that 'OrdersDb' maps (DbSet<Order>); a server function sends all of it to the installed client, so return a DTO with only what the client needs",
                "'ICustomers.BoxesAsync' returns 'OrderBox', which holds 'Order', an entity that 'OrdersDb' maps (DbSet<Order>); a server function sends all of it to the installed client, so return a DTO with only what the client needs",
                "'ICustomers.EnvelopeAsync' returns 'OrderEnvelope', which holds 'Order', an entity that 'OrdersDb' maps (DbSet<Order>); a server function sends all of it to the installed client, so return a DTO with only what the client needs",
                "'ICustomers.FindAsync' returns 'Customer', an entity that 'ShopDb' maps (DbSet<Customer>); a server function sends all of it to the installed client, so return a DTO with only what the client needs",
                "'ICustomers.PageAsync' returns 'CustomerPage', which holds 'Customer', an entity that 'ShopDb' maps (DbSet<Customer>); a server function sends all of it to the installed client, so return a DTO with only what the client needs",
            ],
            diagnostics.Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)).Order(StringComparer.Ordinal));
        Assert.All(diagnostics, diagnostic => Assert.Equal("AIOROS052", diagnostic.Id));
    }

    [Fact]
    [Trait("AC", "CLIENT-19")]
    public async Task AContractProjectHoldsEveryServerFunctionInterfaceAsync()
    {
        const string Contract = """
            namespace Shop.Contracts;
            [Aioros.Functions.ServerFunctions("stock")]
            public interface IStock { System.Threading.Tasks.Task<int> CountAsync(); }
            """;
        const string App = """
            namespace App.Models;
            [Aioros.Functions.ServerFunctions("orders")]
            public interface IOrders { System.Threading.Tasks.Task<int> CountAsync(); }
            """;
        const string Registration = """
            namespace App.Server;
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder) =>
                    Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<Shop.Contracts.IStock, Stock>(builder);
            }
            public sealed class Stock : Shop.Contracts.IStock { public System.Threading.Tasks.Task<int> CountAsync() => System.Threading.Tasks.Task.FromResult(0); }
            """;
        static GeneratorHarness Harness() => new GeneratorHarness()
            .Library("Shop.Contracts", Contract)
            .Source(ServerFunctionGeneratorTests.Hosting)
            .Source(App, "Models/IOrders.cs").Source(Registration, "Program.Server.cs");

        var strict = await Harness().Boundary("reference|Shop.Contracts|Shop.Contracts|Contract").AnalyzeAsync(new ContractAnalyzer());
        var loose = await Harness().AnalyzeAsync(new ContractAnalyzer());

        var outside = Assert.Single(strict);
        Assert.Equal(("AIOROS053", DiagnosticSeverity.Error, "/app/Models/IOrders.cs"), (outside.Id, outside.Severity, outside.Location.GetLineSpan().Path));
        Assert.Equal(
            "'IOrders' is a server function's interface outside the contract project; the app marks Shop.Contracts Aioros=\"Contract\", which then holds every server function's interface, so move it there",
            outside.GetMessage(CultureInfo.InvariantCulture));
        Assert.Empty(loose);
    }
}
