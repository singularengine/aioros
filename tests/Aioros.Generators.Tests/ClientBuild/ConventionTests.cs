using System.Collections.Immutable;
using System.Globalization;
using Aioros.Generators.ClientBuild;
using Aioros.Generators.Tests.Functions;
using Aioros.Generators.Tests.Pages;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.ClientBuild;

public sealed class ConventionTests
{
    private const string LibraryRemedy = "which the installed client would carry; move this code into a server file (the Server/ folder, a *.Server.cs file or Program.Server.cs) and reach it through a server function, or mark the package Aioros=\"Client\" if the installed client really uses it, such as a local SQLite database";

    private const string ImplementationRemedy = "so the installed client would carry its body; move it into the Server/ folder or a *.Server.cs file, or into a project referenced with Aioros=\"Server\"";

    private static readonly string[] ServerImplementations = ["Server/Orders.cs", "Models/Orders.Server.cs", "server/Orders.cs"];

    private static readonly string[] ServerReports = ["Server/ReportsModel.cs", "Models/ReportsModel.Server.cs", "Pages/Page.Loader.cs"];

    private const string Contract = """
        using System.Threading.Tasks;
        namespace App.Models;
        public interface IOrders { Task<int> CountAsync(); }
        """;

    private const string Orders = """
        using System.Threading.Tasks;
        namespace App.Server;
        public sealed class Orders : App.Models.IOrders { public Task<int> CountAsync() => Task.FromResult(1); }
        """;

    private const string Registration = """
        public static class Setup
        {
            public static void Compose(Aioros.Hosting.Builder builder) =>
                Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<App.Models.IOrders, App.Server.Orders>(builder, "orders");
        }
        """;

    private const string Registrations = """
        namespace Microsoft.Extensions.DependencyInjection
        {
            public static class EntityFrameworkServiceCollectionExtensions
            {
                public static object AddDbContext<T>(this object services) => services;
                public static object AddDbContextPool<T>(this object services) => services;
                public static object AddDbContextFactory<T>(this object services) => services;
                public static object AddPooledDbContextFactory<T>(this object services) => services;
            }
            public static class AuthenticationServiceCollectionExtensions { public static object AddAuthentication(this object services) => services; }
            public static class PolicyServiceCollectionExtensions
            {
                public static object AddAuthorization(this object services) => services;
                public static object AddAuthorizationBuilder(this object services) => services;
            }
            public static class AuthorizationServiceCollectionExtensions { public static object AddAuthorizationCore(this object services) => services; }
            public static class IdentityServiceCollectionExtensions
            {
                public static object AddIdentity<TUser, TRole>(this object services) => services;
                public static object AddIdentityCore<TUser>(this object services) => services;
                public static object AddIdentityApiEndpoints<TUser>(this object services) => services;
            }
            public static class IdentityServiceCollectionUIExtensions { public static object AddDefaultIdentity<TUser>(this object services) => services; }
            public static class IdentityEntityFrameworkBuilderExtensions { public static object AddEntityFrameworkStores<T>(this object identity) => identity; }
            public static class DataProtectionServiceCollectionExtensions { public static object AddDataProtection(this object services) => services; }
            public static class HealthCheckServiceCollectionExtensions { public static object AddHealthChecks(this object services) => services; }
            public static class OutputCacheServiceCollectionExtensions { public static object AddOutputCache(this object services) => services; }
        }
        namespace Microsoft.AspNetCore.Builder
        {
            public static class EndpointRouteBuilderExtensions
            {
                public static object Map(this object endpoints, string pattern) => endpoints;
                public static object MapGet(this object endpoints, string pattern) => endpoints;
                public static object MapPost(this object endpoints, string pattern) => endpoints;
                public static object MapPut(this object endpoints, string pattern) => endpoints;
                public static object MapDelete(this object endpoints, string pattern) => endpoints;
                public static object MapPatch(this object endpoints, string pattern) => endpoints;
                public static object MapMethods(this object endpoints, string pattern) => endpoints;
                public static object MapFallback(this object endpoints) => endpoints;
            }
            public static class ControllerEndpointRouteBuilderExtensions
            {
                public static object MapControllers(this object endpoints) => endpoints;
                public static object MapControllerRoute(this object endpoints, string name) => endpoints;
                public static object MapDefaultControllerRoute(this object endpoints) => endpoints;
            }
            public static class HubEndpointRouteBuilderExtensions { public static object MapHub<THub>(this object endpoints, string pattern) => endpoints; }
            public static class HealthCheckEndpointRouteBuilderExtensions { public static object MapHealthChecks(this object endpoints, string pattern) => endpoints; }
            public static class StaticAssetsEndpointRouteBuilderExtensions { public static object MapStaticAssets(this object endpoints) => endpoints; }
            public static class AiorosEndpoints { public static object MapAioros(this object endpoints) => endpoints; }
        }
        namespace Microsoft.AspNetCore.Routing
        {
            public static class IdentityApiEndpointRouteBuilderExtensions { public static object MapIdentityApi<TUser>(this object endpoints) => endpoints; }
        }
        namespace App.Server
        {
            public sealed class ShopDb;
            public sealed class User;
            public sealed class Role;
            public sealed class ChatHub;
        }
        """;

    private const string Program = """
        using Microsoft.AspNetCore.Builder;
        using Microsoft.AspNetCore.Routing;
        using Microsoft.Extensions.DependencyInjection;
        using App.Server;
        public static class Startup
        {
            public static void Compose(object services, object app)
            {
                services.AddDbContext<ShopDb>();
                services.AddDbContextPool<ShopDb>();
                services.AddDbContextFactory<ShopDb>();
                services.AddPooledDbContextFactory<ShopDb>();
                services.AddAuthentication();
                services.AddAuthorization();
                services.AddAuthorizationBuilder();
                services.AddIdentity<User, Role>();
                services.AddIdentityCore<User>();
                services.AddDefaultIdentity<User>();
                services.AddIdentityApiEndpoints<User>();
                services.AddEntityFrameworkStores<ShopDb>();
                services.AddDataProtection();
                app.MapGet("/a");
                app.MapPost("/a");
                app.MapPut("/a");
                app.MapDelete("/a");
                app.MapPatch("/a");
                app.MapMethods("/a");
                app.Map("/a");
                app.MapFallback();
                app.MapControllers();
                app.MapControllerRoute("default");
                app.MapDefaultControllerRoute();
                app.MapHub<ChatHub>("/chat");
                app.MapIdentityApi<User>();
                services.AddAuthorizationCore();
                services.AddHealthChecks();
                app.MapHealthChecks("/health");
                services.AddOutputCache();
                app.MapStaticAssets();
                app.MapAioros();
            }
        }
        """;

    private static readonly (string Assembly, string Code)[] ServerLibraryStubs =
    [
        ("Microsoft.EntityFrameworkCore", "namespace Microsoft.EntityFrameworkCore; public class DbContext { }"),
        ("Microsoft.Data.SqlClient", "namespace Microsoft.Data.SqlClient; public sealed class SqlConnection { }"),
        ("Microsoft.Data.Sqlite", "namespace Microsoft.Data.Sqlite; public sealed class SqliteConnection { }"),
        ("Npgsql", "namespace Npgsql; public sealed class NpgsqlConnection { }"),
        ("MySqlConnector", "namespace MySqlConnector; public sealed class MySqlConnection { }"),
        ("Dapper", "namespace Dapper; public static class SqlMapper { public static int Execute(object connection, string sql) => 0; }"),
        ("Microsoft.AspNetCore.Identity", "namespace Microsoft.AspNetCore.Identity; public class SignInManager<TUser> { }"),
        ("Microsoft.Extensions.Identity.Core", "namespace Microsoft.AspNetCore.Identity; public class UserManager<TUser> { }"),
        ("Microsoft.Extensions.Identity.Stores", "namespace Microsoft.AspNetCore.Identity; public class IdentityUser { }"),
        ("Microsoft.AspNetCore.DataProtection.Abstractions", "namespace Microsoft.AspNetCore.DataProtection; public interface IDataProtectionProvider { }"),
    ];

    private const string Reports = """
        namespace App.Models;
        public sealed class ReportsModel
        {
            public Microsoft.EntityFrameworkCore.DbContext? Context; public Microsoft.EntityFrameworkCore.DbContext? Other;
            public Microsoft.Data.SqlClient.SqlConnection? Sql;
            public Microsoft.Data.Sqlite.SqliteConnection? Sqlite;
            public Npgsql.NpgsqlConnection? Postgres;
            public MySqlConnector.MySqlConnection? MySql;
            public int Rows => Dapper.SqlMapper.Execute(new object(), "select 1");
            public Microsoft.AspNetCore.Identity.SignInManager<Microsoft.AspNetCore.Identity.IdentityUser>? SignIn;
            public Microsoft.AspNetCore.Identity.UserManager<string>? Users;
            public System.Collections.Generic.List<Microsoft.AspNetCore.Identity.IdentityUser>? People;
            public Microsoft.AspNetCore.DataProtection.IDataProtectionProvider? Protection;
        }
        """;

    [Fact]
    [Trait("AC", "CLIENT-36")]
    public async Task TheTransitionalSwitchIsReportedAsync()
    {
        static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string? client)
        {
            var harness = new GeneratorHarness().Source("namespace App.Models; public sealed class HomeModel;", "Models/HomeModel.cs");
            return (client is null ? harness : harness.Property("AiorosClient", client)).AnalyzeAsync(new BoundaryAnalyzer());
        }

        var transitional = await AnalyzeAsync("false");
        var strict = await AnalyzeAsync("true");
        var unset = await AnalyzeAsync(null);

        var reported = Assert.Single(transitional);
        Assert.Equal(("AIOROS062", DiagnosticSeverity.Warning, Location.None), (reported.Id, reported.Severity, reported.Location));
        Assert.Equal(
            "<AiorosClient>false</AiorosClient> is transitional: it lowers the client and server boundary's errors (AIOROS046, AIOROS048, AIOROS049, AIOROS050, AIOROS052, AIOROS060, AIOROS061) to warnings while an app moves to the conventions, and it will be removed at the beta; fix those warnings and remove the property",
            reported.GetMessage(CultureInfo.InvariantCulture));
        Assert.DoesNotContain(strict, diagnostic => diagnostic.Id == "AIOROS062");
        Assert.DoesNotContain(unset, diagnostic => diagnostic.Id == "AIOROS062");
    }

    [Fact]
    [Trait("AC", "CLIENT-39")]
    public async Task AServerFunctionsImplementationLivesInServerCodeAsync()
    {
        static GeneratorHarness App() => new GeneratorHarness().Source(ServerFunctionGeneratorTests.Hosting).Source(Contract, "Models/IOrders.cs").Source(Registration, "Program.Server.cs");
        static GeneratorHarness Referenced(string library) => new GeneratorHarness()
            .Library(library, "namespace Shop.Logic { public interface IOrders { System.Threading.Tasks.Task<int> CountAsync(); } public sealed class Orders : IOrders { public System.Threading.Tasks.Task<int> CountAsync() => System.Threading.Tasks.Task.FromResult(1); } }", Libraries.Framework)
            .Source(ServerFunctionGeneratorTests.Hosting)
            .Source(Registration.Replace("App.Models.IOrders, App.Server.Orders", "Shop.Logic.IOrders, Shop.Logic.Orders", StringComparison.Ordinal), "Program.Server.cs");

        var client = await App().Source(Orders, "Models/Orders.cs").AnalyzeAsync(new ServerRegistrationAnalyzer());
        var transitional = await App().Source(Orders, "Models/Orders.cs").Property("AiorosClient", "false").AnalyzeAsync(new ServerRegistrationAnalyzer());
        var partial = await App()
            .Source(Orders.Replace("public sealed class Orders", "public sealed partial class Orders", StringComparison.Ordinal), "Models/Orders.cs")
            .Source("namespace App.Server; public sealed partial class Orders { public int Extra => 2; }", "Models/Orders.More.cs")
            .Source("namespace App.Server; public sealed partial class Orders { public int Secret => 3; }", "Server/Orders.cs")
            .AnalyzeAsync(new ServerRegistrationAnalyzer());
        var allowed = await Task.WhenAll(ServerImplementations.Select(path => App().Source(Orders, path).AnalyzeAsync(new ServerRegistrationAnalyzer())));
        var backend = await Referenced("Shop.Backend").Boundary("reference|Shop.Backend||Server", "edge||Shop.Backend/1.0.0").AnalyzeAsync(new ServerRegistrationAnalyzer());
        var logic = await Referenced("Shop.Logic").Boundary("reference|Shop.Logic||", "edge||Shop.Logic/1.0.0").AnalyzeAsync(new ServerRegistrationAnalyzer());

        var reported = Assert.Single(client);
        var text = await reported.Location.SourceTree!.GetTextAsync(TestContext.Current.CancellationToken);
        Assert.Equal(("AIOROS060", DiagnosticSeverity.Error, "/app/Models/Orders.cs", "Orders"), (reported.Id, reported.Severity, reported.Location.GetLineSpan().Path, text.ToString(reported.Location.SourceSpan)));
        Assert.Equal($"'Orders' implements the server function 'IOrders', but it is declared in Models/Orders.cs, client code, {ImplementationRemedy}", reported.GetMessage(CultureInfo.InvariantCulture));
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(transitional).Severity);
        Assert.Equal(["/app/Models/Orders.More.cs", "/app/Models/Orders.cs"], partial.Select(diagnostic => diagnostic.Location.GetLineSpan().Path).Order(StringComparer.Ordinal));
        Assert.All(allowed, diagnostics => Assert.Empty(diagnostics));
        Assert.Empty(backend);
        var leaked = Assert.Single(logic);
        Assert.Equal(("AIOROS060", "/app/Program.Server.cs"), (leaked.Id, leaked.Location.GetLineSpan().Path));
        Assert.Equal($"'Orders' implements the server function 'IOrders', but it is declared in Shop.Logic, a client reference, {ImplementationRemedy}", leaked.GetMessage(CultureInfo.InvariantCulture));
    }

    [Fact]
    [Trait("AC", "CLIENT-40")]
    public async Task EveryServerOnlyRegistrationInClientCodeIsReportedAsync()
    {
        static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string path) =>
            new GeneratorHarness().Source(Registrations, "Server/Stubs.cs").Source(Program, path).AnalyzeAsync(new ServerRegistrationAnalyzer());

        var client = await AnalyzeAsync("Program.cs");
        var allowed = await Task.WhenAll(AnalyzeAsync("Program.Server.cs"), AnalyzeAsync("Server/Startup.cs"));

        Assert.All(client, diagnostic => Assert.Equal(("AIOROS048", DiagnosticSeverity.Error), (diagnostic.Id, diagnostic.Severity)));
        Assert.Equal(
            [
                "AddDbContext<ShopDb>(...)", "AddDbContextPool<ShopDb>(...)", "AddDbContextFactory<ShopDb>(...)", "AddPooledDbContextFactory<ShopDb>(...)",
                "AddAuthentication(...)", "AddAuthorization(...)", "AddAuthorizationBuilder(...)",
                "AddIdentity<User, Role>(...)", "AddIdentityCore<User>(...)", "AddDefaultIdentity<User>(...)", "AddIdentityApiEndpoints<User>(...)", "AddEntityFrameworkStores<ShopDb>(...)",
                "AddDataProtection(...)",
                "MapGet(...)", "MapPost(...)", "MapPut(...)", "MapDelete(...)", "MapPatch(...)", "MapMethods(...)", "Map(...)", "MapFallback(...)",
                "MapControllers(...)", "MapControllerRoute(...)", "MapDefaultControllerRoute(...)", "MapHub<ChatHub>(...)", "MapIdentityApi<User>(...)",
            ],
            client.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture).Split('\'')[1]));
        Assert.Equal(
            "'AddDbContext<ShopDb>(...)' is in client code, so the installed client would carry it; move it into AiorosApplication.Server(builder) in a server file (Program.Server.cs, a *.Server.cs file or the Server/ folder), which the client is built without",
            client.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).First().GetMessage(CultureInfo.InvariantCulture));
        Assert.All(allowed, diagnostics => Assert.Empty(diagnostics));
    }

    [Fact]
    [Trait("AC", "CLIENT-41")]
    public async Task KnownServerOnlyLibrariesAreUsedOnlyFromServerCodeAsync()
    {
        static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string path, bool transitional = false)
        {
            var harness = ServerLibraryStubs.Aggregate(new GeneratorHarness(), (app, stub) => app.Library(stub.Assembly, stub.Code, Libraries.Framework)).Source(Reports, path);
            return (transitional ? harness.Property("AiorosClient", "false") : harness).AnalyzeAsync(new BoundaryAnalyzer());
        }

        var client = await AnalyzeAsync("Models/ReportsModel.cs");
        var transitional = (await AnalyzeAsync("Models/ReportsModel.cs", transitional: true)).Where(diagnostic => diagnostic.Id != "AIOROS062").ToList();
        var allowed = await Task.WhenAll(ServerReports.Select(path => AnalyzeAsync(path)));

        Assert.Equal(
            [
                (4, "DbContext", "Entity Framework Core"),
                (5, "SqlConnection", "Microsoft.Data.SqlClient"),
                (6, "SqliteConnection", "Microsoft.Data.Sqlite"),
                (7, "NpgsqlConnection", "Npgsql"),
                (8, "MySqlConnection", "MySqlConnector"),
                (9, "SqlMapper", "Dapper"),
                (10, "SignInManager", "ASP.NET Core Identity"),
                (11, "UserManager", "ASP.NET Core Identity"),
                (12, "IdentityUser", "ASP.NET Core Identity"),
                (13, "IDataProtectionProvider", "ASP.NET Core Data Protection"),
            ],
            client.Select(diagnostic => (diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.GetMessage(CultureInfo.InvariantCulture).Split('\'')[3], diagnostic.GetMessage(CultureInfo.InvariantCulture).Split(" from ")[1].Split(", a server-only")[0])).Order());
        Assert.All(client, diagnostic => Assert.Equal(("AIOROS061", DiagnosticSeverity.Error, "/app/Models/ReportsModel.cs"), (diagnostic.Id, diagnostic.Severity, diagnostic.Location.GetLineSpan().Path)));
        Assert.Contains($"'ReportsModel' uses 'DbContext' from Entity Framework Core, a server-only library, {LibraryRemedy}", client.Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)));
        Assert.Equal(client.Length, transitional.Count);
        Assert.All(transitional, diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.All(allowed, diagnostics => Assert.Empty(diagnostics));
    }

    [Fact]
    [Trait("AC", "CLIENT-42")]
    public async Task APackageMarkedClientMayBeUsedInClientCodeAsync()
    {
        const string Local = """
            namespace App.Models;
            public sealed class NotesModel
            {
                public Microsoft.EntityFrameworkCore.DbContext? Context;
                public Microsoft.Data.Sqlite.SqliteConnection? Connection;
                public int Rows => Dapper.SqlMapper.Execute(new object(), "select 1");
            }
            """;
        var diagnostics = await ServerLibraryStubs.Where(stub => stub.Assembly is "Microsoft.EntityFrameworkCore" or "Microsoft.Data.Sqlite" or "Dapper")
            .Aggregate(new GeneratorHarness(), (app, stub) => app.Library(stub.Assembly, stub.Code, Libraries.Framework))
            .Source(Local, "Models/NotesModel.cs")
            .Boundary(
                "client|Microsoft.EntityFrameworkCore.Sqlite",
                "reference|Microsoft.EntityFrameworkCore|Microsoft.EntityFrameworkCore|",
                "reference|Microsoft.Data.Sqlite|Microsoft.Data.Sqlite.Core|",
                "reference|Dapper|Dapper|",
                "edge||Microsoft.EntityFrameworkCore.Sqlite/11.0.0",
                "edge||Dapper/2.1.66",
                "edge|Microsoft.EntityFrameworkCore.Sqlite/11.0.0|Microsoft.EntityFrameworkCore/11.0.0",
                "edge|Microsoft.EntityFrameworkCore.Sqlite/11.0.0|Microsoft.Data.Sqlite/11.0.0",
                "edge|Microsoft.Data.Sqlite/11.0.0|Microsoft.Data.Sqlite.Core/11.0.0")
            .AnalyzeAsync(new BoundaryAnalyzer());

        var reported = Assert.Single(diagnostics);
        Assert.Equal(("AIOROS061", 6), (reported.Id, reported.Location.GetLineSpan().StartLinePosition.Line + 1));
        Assert.StartsWith("'NotesModel' uses 'SqlMapper' from Dapper, a server-only library", reported.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }
}
