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
            public static class MapExtensions { public static object Map(this object app, string path, System.Action<object> configuration) => app; }
            public static class MapWhenExtensions { public static object MapWhen(this object app, System.Func<object, bool> predicate, System.Action<object> configuration) => app; }
            public static class RunExtensions { public static void Run(this object app, System.Func<object, System.Threading.Tasks.Task> handler) { } }
            public static class UseExtensions { public static object Use(this object app, System.Func<object, System.Func<System.Threading.Tasks.Task>, System.Threading.Tasks.Task> middleware) => app; }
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
                app.Map("/legacy", branch => { });
                app.MapWhen(context => true, branch => { });
                app.Run(context => System.Threading.Tasks.Task.CompletedTask);
                app.Use((context, next) => System.Threading.Tasks.Task.CompletedTask);
                app.Use((context, next) => next());
                app.Use(Middleware);
                services.AddAuthorizationCore();
                services.AddHealthChecks();
                app.MapHealthChecks("/health");
                services.AddOutputCache();
                app.MapStaticAssets();
                app.MapAioros();
            }

            private static System.Threading.Tasks.Task Middleware(object context, System.Func<System.Threading.Tasks.Task> next) => next();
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
            "<AiorosClient>false</AiorosClient> is transitional: it lowers the client and server boundary's errors (AIOROS046, AIOROS048, AIOROS049, AIOROS050, AIOROS052, AIOROS060, AIOROS061, AIOROS063) to warnings while an app moves to the conventions, and it will be removed at the beta; fix those warnings and remove the property",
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
                "Map(...)", "MapWhen(...)", "Run(...)", "Use(...)",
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

    private const string Dependencies = """
        namespace Microsoft.Extensions.DependencyInjection
        {
            public static class ServiceCollectionServiceExtensions
            {
                public static object AddScoped<TService, TImplementation>(this object services) where TImplementation : TService => services;
                public static object AddScoped<TService>(this object services, System.Func<System.IServiceProvider, TService> factory) => services;
                public static object AddSingleton<TService, TImplementation>(this object services) where TImplementation : TService => services;
            }
        }
        namespace Microsoft.Extensions.DependencyInjection.Extensions
        {
            public static class ServiceCollectionDescriptorExtensions
            {
                public static void TryAddTransient(this object services, System.Type service, System.Type implementation) { }
            }
        }
        namespace Aioros.Functions
        {
            [System.AttributeUsage(System.AttributeTargets.Interface)]
            public sealed class ServerFunctionsAttribute(string group) : System.Attribute { public string Group { get; } = group; }
        }
        namespace App.Models
        {
            public interface IFour { System.Threading.Tasks.Task<int> CountAsync(); }
            [Aioros.Functions.ServerFunctions("three")]
            public interface IThree { System.Threading.Tasks.Task<int> CountAsync(); }
            public interface IClock { int Now { get; } }
        }
        """;

    private const string Implementations = """
        namespace App.Models;
        public sealed class ClientFour : IFour { public System.Threading.Tasks.Task<int> CountAsync() => System.Threading.Tasks.Task.FromResult(4); }
        public sealed class ClientThree : IThree { public System.Threading.Tasks.Task<int> CountAsync() => System.Threading.Tasks.Task.FromResult(3); }
        public sealed class Clock : IClock { public int Now => 0; }
        """;

    private const string ServerFour = """
        namespace App.Server;
        public sealed class ServerFour : App.Models.IFour { public System.Threading.Tasks.Task<int> CountAsync() => System.Threading.Tasks.Task.FromResult(44); }
        public sealed class ServerThree : App.Models.IThree { public System.Threading.Tasks.Task<int> CountAsync() => System.Threading.Tasks.Task.FromResult(33); }
        """;

    [Fact]
    [Trait("AC", "CLIENT-44")]
    public async Task AServerFunctionsInterfaceRegisteredAgainWithClientCodeIsReportedAsync()
    {
        const string Overrides = """
            using App.Models;
            using Microsoft.Extensions.DependencyInjection;
            using Microsoft.Extensions.DependencyInjection.Extensions;
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder, object services)
                {
                    Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IFour, App.Server.ServerFour>(builder, "four");
                    services.AddScoped<IFour>(_ => new ClientFour());
                    services.AddScoped<IThree, ClientThree>();
                    services.TryAddTransient(typeof(IFour), typeof(ClientFour));
                    services.AddSingleton<IFour, ClientFour>();
                    services.AddScoped<IClock, Clock>();
                }
            }
            """;
        const string Allowed = """
            using App.Models;
            using Microsoft.Extensions.DependencyInjection;
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder, object services)
                {
                    Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IFour, App.Server.ServerFour>(builder, "four");
                    services.AddScoped<IFour>(provider => Create(provider));
                    services.AddScoped<IThree, App.Server.ServerThree>();
                    services.AddSingleton<IFour, App.Server.ServerFour>();
                }

                private static IFour Create(System.IServiceProvider provider) => new App.Server.ServerFour();
            }
            """;
        const string Factory = """
            using App.Models;
            using Microsoft.Extensions.DependencyInjection;
            public static class Wiring
            {
                public static void Compose(object services) => services.AddScoped<IFour>(provider => (IFour)provider.GetService(typeof(IFour))!);
            }
            """;
        static GeneratorHarness App() => new GeneratorHarness().Source(ServerFunctionGeneratorTests.Hosting).Source(Dependencies, "Models/Contracts.cs").Source(Implementations, "Models/ClientFour.cs").Source(ServerFour, "Server/ServerFour.cs");

        var reported = (await App().Source(Overrides, "Program.Server.cs").AnalyzeGeneratedAsync(new ServerRegistrationAnalyzer())).Where(diagnostic => diagnostic.Id == "AIOROS060").ToList();
        var allowed = await App().Source(Allowed, "Program.Server.cs").AnalyzeGeneratedAsync(new ServerRegistrationAnalyzer());
        var factory = await App().Source(Allowed, "Program.Server.cs").Source(Factory, "Models/Wiring.cs").AnalyzeGeneratedAsync(new ServerRegistrationAnalyzer());

        Assert.Equal(
            [
                (9, $"'ClientFour' implements the server function 'IFour', but it is declared in Models/ClientFour.cs, client code, {ImplementationRemedy}"),
                (10, $"'ClientThree' implements the server function 'IThree', but it is declared in Models/ClientFour.cs, client code, {ImplementationRemedy}"),
                (11, $"'ClientFour' implements the server function 'IFour', but it is declared in Models/ClientFour.cs, client code, {ImplementationRemedy}"),
                (12, $"'ClientFour' implements the server function 'IFour', but it is declared in Models/ClientFour.cs, client code, {ImplementationRemedy}"),
            ],
            reported.Select(diagnostic => (diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.GetMessage(CultureInfo.InvariantCulture))).Order());
        Assert.All(reported, diagnostic => Assert.Equal(("/app/Program.Server.cs", DiagnosticSeverity.Error), (diagnostic.Location.GetLineSpan().Path, diagnostic.Severity)));
        Assert.Empty(allowed);
        var wiring = Assert.Single(factory, diagnostic => diagnostic.Id == "AIOROS060");
        Assert.Equal(("/app/Models/Wiring.cs", $"'IFour's factory' implements the server function 'IFour', but it is declared in Models/Wiring.cs, client code, {ImplementationRemedy}"), (wiring.Location.GetLineSpan().Path, wiring.GetMessage(CultureInfo.InvariantCulture)));
    }

    [Fact]
    [Trait("AC", "CLIENT-45")]
    public async Task AServerOnlyLibraryAClientReferenceBringsIsReportedAsync()
    {
        const string Helper = "namespace HelperLib; public sealed class Store { public int Count() => 0; }";
        const string Uses = "namespace App.Models; public sealed class HomeModel { public int Rows => new HelperLib.Store().Count(); }";
        string[] graph =
        [
            "reference|HelperLib|HelperLib|",
            "reference|Microsoft.EntityFrameworkCore.InMemory|Microsoft.EntityFrameworkCore.InMemory|",
            "reference|Microsoft.EntityFrameworkCore|Microsoft.EntityFrameworkCore|",
            "reference|Microsoft.EntityFrameworkCore.Abstractions|Microsoft.EntityFrameworkCore.Abstractions|",
            "reference|Dapper|Dapper|",
            "reference|Humanizer|Humanizer.Core|",
            "edge||HelperLib/1.0.0",
            "edge||Dapper/2.1.66",
            "edge||Humanizer.Core/2.14.1",
            "edge|HelperLib/1.0.0|Microsoft.EntityFrameworkCore.InMemory/11.0.0",
            "edge|Microsoft.EntityFrameworkCore.InMemory/11.0.0|Microsoft.EntityFrameworkCore/11.0.0",
            "edge|Microsoft.EntityFrameworkCore/11.0.0|Microsoft.EntityFrameworkCore.Abstractions/11.0.0",
        ];
        Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string? output, string? client = null, params string[] marks) =>
            WithOutput(new GeneratorHarness().Library("HelperLib", Helper, Libraries.Framework).Source(Uses, "Models/HomeModel.cs").Boundary([.. graph.Select(line => Marked(line, marks)), .. Clients(client)]), output, client)
                .AnalyzeAsync(new BoundaryAnalyzer());

        var app = (await AnalyzeAsync("Exe")).Where(diagnostic => diagnostic.Id == "AIOROS063").ToList();
        var transitional = (await AnalyzeAsync("Exe", "transitional")).Where(diagnostic => diagnostic.Id == "AIOROS063").ToList();
        var server = await AnalyzeAsync("Exe", null, "HelperLib|Server", "Dapper|Server");
        var marked = await AnalyzeAsync("WinExe", null, "HelperLib|Client", "Dapper|Client");
        var package = (await AnalyzeAsync("Exe", "Microsoft.EntityFrameworkCore.InMemory")).Where(diagnostic => diagnostic.Id == "AIOROS063").ToList();
        var library = await AnalyzeAsync("Library");

        Assert.Equal(
            [
                "Dapper, a server-only library, reaches the installed client through Dapper, so the installed client would carry it; mark Dapper Aioros=\"Server\" if only the server uses it, or Aioros=\"Client\" if the installed client really uses it, such as a local SQLite database",
                "Entity Framework Core, a server-only library, reaches the installed client through HelperLib > Microsoft.EntityFrameworkCore.InMemory, so the installed client would carry it; mark HelperLib Aioros=\"Server\" if only the server uses it, or Aioros=\"Client\" if the installed client really uses it, such as a local SQLite database",
            ],
            app.Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)).Order(StringComparer.Ordinal));
        Assert.All(app, diagnostic => Assert.Equal((DiagnosticSeverity.Error, Location.None), (diagnostic.Severity, diagnostic.Location)));
        Assert.Equal([DiagnosticSeverity.Warning, DiagnosticSeverity.Warning], transitional.Select(diagnostic => diagnostic.Severity));
        Assert.DoesNotContain(server, diagnostic => diagnostic.Id == "AIOROS063");
        Assert.DoesNotContain(marked, diagnostic => diagnostic.Id == "AIOROS063");
        Assert.StartsWith("Dapper, ", Assert.Single(package).GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.DoesNotContain(library, diagnostic => diagnostic.Id == "AIOROS063");

        static string Marked(string line, string[] marks) =>
            marks.Select(mark => mark.Split('|')).FirstOrDefault(mark => line == $"reference|{mark[0]}|{mark[0]}|") is { } found ? line + found[1] : line;

        static string[] Clients(string? client) => client is null or "transitional" ? [] : ["client|" + client];

        static GeneratorHarness WithOutput(GeneratorHarness harness, string? output, string? client)
        {
            var typed = output is null ? harness : harness.Property("OutputType", output);
            return client == "transitional" ? typed.Property("AiorosClient", "false") : typed;
        }
    }

    [Fact]
    [Trait("AC", "CLIENT-46")]
    public async Task AnEndpointExtensionOfAClientReferenceIsReportedAsync()
    {
        const string Routing = """
            namespace Microsoft.AspNetCore.Routing { public interface IEndpointRouteBuilder { } }
            namespace Microsoft.AspNetCore.Builder
            {
                public interface IEndpointConventionBuilder { }
                public interface IApplicationBuilder { }
                public static class HealthCheckEndpointRouteBuilderExtensions { public static IEndpointConventionBuilder MapHealthChecks(this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints, string pattern) => null!; }
            }
            """;
        const string RouteLib = """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Routing;
            namespace RouteLib
            {
                public static class Routes
                {
                    public static void MapLibStuff(this IEndpointRouteBuilder endpoints) { }
                    public static IEndpointConventionBuilder MapReport(this IApplicationBuilder app) => null!;
                    public static IApplicationBuilder UseLibHeaders(this IApplicationBuilder app) => app;
                }
                public static class Reports { public static void Map(IEndpointRouteBuilder endpoints) { } }
            }
            """;
        const string Aioros = "namespace Aioros { public static class Endpoints { public static void MapAioros(this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints) { } } }";
        const string Startup = """
            using Microsoft.AspNetCore.Builder;
            using RouteLib;
            using Aioros;
            public static class Startup
            {
                public static void Compose(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder app, IApplicationBuilder pipeline)
                {
                    app.MapLibStuff();
                    Reports.Map(app);
                    pipeline.MapReport();
                    pipeline.UseLibHeaders();
                    app.MapAioros();
                    app.MapHealthChecks("/health");
                }
            }
            """;
        static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string path) => new GeneratorHarness()
            .Library("Microsoft.AspNetCore.Routing", Routing, Libraries.Framework)
            .Library("RouteLib", RouteLib, Libraries.FrameworkAndLibraries)
            .Library("Aioros", Aioros, Libraries.FrameworkAndLibraries)
            .Source(Startup, path)
            .Boundary("reference|RouteLib|RouteLib|", "reference|Aioros|Aioros|", "edge||RouteLib/1.0.0", "edge||Aioros/1.0.0")
            .AnalyzeAsync(new ServerRegistrationAnalyzer());

        var client = await AnalyzeAsync("Program.cs");
        var server = await AnalyzeAsync("Program.Server.cs");

        Assert.Equal(
            [
                (8, "'MapLibStuff(...)' is in client code, so the installed client would carry it; move it into AiorosApplication.Server(builder) in a server file (Program.Server.cs, a *.Server.cs file or the Server/ folder), which the client is built without"),
                (9, "'Map(...)' is in client code, so the installed client would carry it; move it into AiorosApplication.Server(builder) in a server file (Program.Server.cs, a *.Server.cs file or the Server/ folder), which the client is built without"),
                (10, "'MapReport(...)' is in client code, so the installed client would carry it; move it into AiorosApplication.Server(builder) in a server file (Program.Server.cs, a *.Server.cs file or the Server/ folder), which the client is built without"),
            ],
            client.Select(diagnostic => (diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.GetMessage(CultureInfo.InvariantCulture))).Order());
        Assert.All(client, diagnostic => Assert.Equal(("AIOROS048", DiagnosticSeverity.Error), (diagnostic.Id, diagnostic.Severity)));
        Assert.Empty(server);
    }
}
