using System.Collections.Immutable;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Aioros.Generators.Tests.Pages;
using Aioros.Runtime.Functions;

namespace Aioros.Generators.Tests.Functions;

public sealed class ServerFunctionGeneratorTests
{
    internal const string Hosting = """
        namespace Microsoft.AspNetCore.Authorization
        {
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method, AllowMultiple = true)]
            public sealed class AuthorizeAttribute : System.Attribute
            {
                public AuthorizeAttribute() { }
                public AuthorizeAttribute(string policy) => Policy = policy;
                public string? Policy { get; set; }
                public string? Roles { get; set; }
            }

            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method)]
            public sealed class AllowAnonymousAttribute : System.Attribute { }
        }

        namespace Aioros.Hosting
        {
            public sealed class Builder { }

            public sealed record AiorosApp(
                System.Collections.Immutable.ImmutableArray<Aioros.Pages.PageDefinition> Pages, System.Func<System.Type>? ApplicationType, System.Reflection.Assembly Assembly,
                string ProjectDirectory, Aioros.Pages.PageDefinition? NotFound = null, Aioros.Pages.PageDefinition? Error = null)
            {
                public System.Collections.Immutable.ImmutableArray<Aioros.Runtime.Functions.ServerFunctionGroup> Functions { get; init; } = [];

                public System.Collections.Immutable.ImmutableArray<Aioros.Runtime.Pages.NavigationInterface> Navigators { get; init; } = [];


                public System.Collections.Immutable.ImmutableArray<Aioros.Runtime.Rendering.MemberAccessor> Accessors { get; init; } = [];
            }

            public static class AiorosHost
            {
                public static Builder CreateBuilder(string[] args, AiorosApp app) => new();
            }
        }

        namespace Microsoft.AspNetCore.Builder
        {
            public static class AiorosFunctionRegistration
            {
                public static Aioros.Hosting.Builder AddServerFunction<TInterface, TImplementation>(this Aioros.Hosting.Builder builder, string? group = null)
                    where TInterface : class
                    where TImplementation : class, TInterface => builder;
            }
        }
        """;

    internal static readonly string Inheritable = Hosting
        .Replace("public sealed class AuthorizeAttribute : System.Attribute", "public class AuthorizeAttribute : System.Attribute, IAuthorizeData", StringComparison.Ordinal)
        .Replace("public string? Roles { get; set; }", "public string? Roles { get; set; }\n        public string? AuthenticationSchemes { get; set; }", StringComparison.Ordinal)
        .Replace("public sealed class AllowAnonymousAttribute : System.Attribute { }", "public class AllowAnonymousAttribute : System.Attribute, IAllowAnonymous { }\n    public interface IAuthorizeData { string? Policy { get; set; } string? Roles { get; set; } string? AuthenticationSchemes { get; set; } }\n    public interface IAllowAnonymous { }", StringComparison.Ordinal);

    private const string Orders = """
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using Aioros.Functions;

        namespace Shop;

        public interface IOrders
        {
            Task<Total> CreateAsync(string product, int quantity, CancellationToken cancellationToken);

            [ServerFunction("wipe")]
            Task ClearAsync();
        }

        public sealed record Total(string Product, int Quantity);

        [Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class Orders : IOrders
        {
            public List<string> Log { get; } = [];

            public Task<Total> CreateAsync(string product, int quantity, CancellationToken cancellationToken) => Task.FromResult(new Total(product, quantity * 2));

            public Task ClearAsync()
            {
                Log.Add("cleared");
                return Task.CompletedTask;
            }
        }
        """;

    private const string Registered = """
        namespace Shop;

        public static class Composition
        {
            public static void Compose(Aioros.Hosting.Builder builder) => Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IOrders, Orders>(builder, "orders");
        }
        """;

    [Fact]
    [Trait("AC", "FUNCTIONS-01")]
    public async Task ClientsCallTheServerOverHttpAsync()
    {
        var assembly = Build(Orders, Registered).Load();
        var server = new Recorder();
        var client = Activator.CreateInstance(assembly.GetType("Shop.OrdersClient")!, new HttpClient(server) { BaseAddress = new Uri("http://app.test") })!;
        var contract = (string)assembly.GetType("Shop.OrdersClient")!.GetField("Contract", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        var orders = assembly.GetType("Shop.IOrders")!;

        var created = (Task)orders.GetMethod("CreateAsync")!.Invoke(client, ["pen", 2, CancellationToken.None])!;
        await created;
        var total = created.GetType().GetProperty("Result")!.GetValue(created)!;
        await (Task)orders.GetMethod("ClearAsync")!.Invoke(client, [])!;

        Assert.Equal(("POST", "/_sf/orders/create", "1", contract), server.Requests[0].Head);
        Assert.Equal("{\"product\":\"pen\",\"quantity\":2}", server.Requests[0].Body);
        Assert.Equal("Total { Product = pen, Quantity = 4 }", total.ToString());
        Assert.Equal(("POST", "/_sf/orders/wipe", "1", contract), server.Requests[1].Head);
        Assert.Equal("{}", server.Requests[1].Body);
        Assert.Matches("^[0-9a-f]{16}$", contract);
    }

    [Fact]
    [Trait("AC", "FUNCTIONS-02")]
    public async Task GroupsRunTheImplementationInProcessAsync()
    {
        var result = Build(Orders, Registered);
        var assembly = result.Load();
        var group = Group(assembly, "Shop.OrdersFunctions");
        var service = Activator.CreateInstance(assembly.GetType("Shop.Orders")!)!;
        using var arguments = JsonDocument.Parse("{\"product\":\"ink\",\"quantity\":3}");

        var created = await group.Routes.Single(route => route.Name == "create").Invoke(service, arguments.RootElement, CancellationToken.None);
        var cleared = await group.Routes.Single(route => route.Name == "wipe").Invoke(service, arguments.RootElement, CancellationToken.None);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(("orders", "Shop.IOrders"), (group.Group, group.Interface.FullName));
        Assert.Equal("Total { Product = ink, Quantity = 6 }", created?.ToString());
        Assert.Null(cleared);
        Assert.Equal(["cleared"], (List<string>)service.GetType().GetProperty("Log")!.GetValue(service)!);
        Assert.Equal(group.Contract, Group(Build(Orders, Registered).Load(), "Shop.OrdersFunctions").Contract);
        Assert.NotEqual(group.Contract, Group(Build(Orders.Replace("int quantity,", "int quantity, bool gift,", StringComparison.Ordinal), Registered).Load(), "Shop.OrdersFunctions").Contract);
        Assert.NotEqual(group.Contract, Group(Build(Orders.Replace("record Total(string Product, int Quantity)", "record Total(string Product, int Count)", StringComparison.Ordinal), Registered).Load(), "Shop.OrdersFunctions").Contract);
        Assert.NotEqual(group.Contract, Group(Build(Orders.Replace("record Total(string Product, int Quantity)", "record Total(string Product, long Quantity)", StringComparison.Ordinal), Registered).Load(), "Shop.OrdersFunctions").Contract);
        Assert.Single(Registry(assembly));
    }

    [Fact]
    [Trait("AC", "FUNCTIONS-07")]
    public void TheServerFunctionsAttributeStillDeclaresAGroup()
    {
        var marked = Orders
            .Replace("public interface IOrders", "[ServerFunctions(\"orders\")]\npublic interface IOrders", StringComparison.Ordinal)
            .Replace("    Task<Total> CreateAsync(string product, int quantity, CancellationToken cancellationToken);", "    [Microsoft.AspNetCore.Authorization.AllowAnonymous]\n    Task<Total> CreateAsync(string product, int quantity, CancellationToken cancellationToken);", StringComparison.Ordinal)
            .Replace("[ServerFunction(\"wipe\")]", "[ServerFunction(\"wipe\")]\n    [Microsoft.AspNetCore.Authorization.Authorize(\"admins\")]", StringComparison.Ordinal);
        var attributed = Build(marked);
        var legacy = Group(attributed.Load(), "Shop.OrdersFunctions");
        var registered = Group(Build(Orders, Registered).Load(), "Shop.OrdersFunctions");
        var both = Group(Build(marked.Replace("[ServerFunctions(\"orders\")]", "[ServerFunctions(\"legacy\")]", StringComparison.Ordinal), Registered).Load(), "Shop.OrdersFunctions");

        Assert.Empty(attributed.Diagnostics);
        Assert.Equal((registered.Group, registered.Contract), (legacy.Group, legacy.Contract));
        Assert.Equal(registered.Routes.Select(route => route.Name), legacy.Routes.Select(route => route.Name));
        Assert.Empty(legacy.Routes.Single(route => route.Name == "create").Access);
        Assert.Equal([new ServerFunctionAccess("admins", null)], legacy.Routes.Single(route => route.Name == "wipe").Access);
        Assert.Equal(("orders", registered.Contract), (both.Group, both.Contract));
    }

    [Fact]
    [Trait("AC", "FUNCTIONS-08")]
    public void GroupsDefaultToTheInterfaceName()
    {
        var result = Build("""
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Builder;
            namespace Board;
            public interface IBoardFunctions { Task<int> MoveAsync(string item); }
            [Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class BoardFunctions : IBoardFunctions { public Task<int> MoveAsync(string item) => Task.FromResult(item.Length); }
            public interface IOrderBook { Task OpenAsync(); }
            [Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class OrderBook : IOrderBook { public Task OpenAsync() => Task.CompletedTask; }
            public interface INotRegistered { Task OpenAsync(); }
            [Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class NotRegistered : INotRegistered { public Task OpenAsync() => Task.CompletedTask; }
            public static class Other { public static void AddServerFunction<TInterface, TImplementation>(this string text) { } }
            public static class BoardSetup
            {
                public static Aioros.Hosting.Builder AddBoard(this Aioros.Hosting.Builder builder)
                {
                    builder.AddServerFunction<IBoardFunctions, BoardFunctions>();
                    "text".AddServerFunction<INotRegistered, NotRegistered>();
                    return builder.AddServerFunction<IBoardFunctions, BoardFunctions>();
                }
            }
            """, """
            using Microsoft.AspNetCore.Builder;
            namespace Board;
            public static class Program
            {
                public static void Main(string[] args)
                {
                    var builder = AiorosApplication.CreateBuilder(args);
                    builder.AddBoard();
                    builder.AddServerFunction<IOrderBook, OrderBook>();
                }
            }
            """);
        var assembly = result.Load();

        Assert.Empty(result.Diagnostics);
        Assert.Equal(["board", "orderBook"], Registry(assembly).Select(group => group.Group).Order(StringComparer.Ordinal));
        Assert.Equal("/_sf/board/move", ServerFunctionGroup.Path(Group(assembly, "Board.BoardFunctionsFunctions").Group, "move"));
        Assert.Null(assembly.GetType("Board.NotRegisteredFunctions"));
    }

    [Fact]
    [Trait("AC", "FUNCTIONS-09")]
    public void AccessRulesComeFromTheImplementation()
    {
        var result = Build("""
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Authorization;
            namespace Shop;
            public interface IStore { Task BrowseAsync(); Task BuyAsync(int id); Task RefundAsync(int id); }
            public interface IPublicStore { Task BrowseAsync(); Task BuyAsync(int id); }
            public sealed class Store : IStore
            {
                public Task BrowseAsync() => Task.CompletedTask;
                [Authorize("admins", Roles = "owner")] public Task BuyAsync(int id) => Task.CompletedTask;
                [Authorize] Task IStore.RefundAsync(int id) => Task.CompletedTask;
            }
            [Authorize]
            public sealed class PublicStore : IPublicStore
            {
                [AllowAnonymous] public Task BrowseAsync() => Task.CompletedTask;
                [Authorize(Roles = "buyer")] public Task BuyAsync(int id) => Task.CompletedTask;
            }
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder)
                {
                    Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IStore, Store>(builder);
                    Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IPublicStore, PublicStore>(builder);
                }
            }
            """);
        var assembly = result.Load();
        var store = Group(assembly, "Shop.StoreFunctions").Routes.ToDictionary(route => route.Name, route => route.Access);
        var open = Group(assembly, "Shop.PublicStoreFunctions").Routes.ToDictionary(route => route.Name, route => route.Access);

        Assert.Equal(["AIOROS046"], result.Diagnostics.Select(diagnostic => diagnostic.Id));
        Assert.Empty(store["browse"]);
        Assert.Equal([new ServerFunctionAccess("admins", "owner")], store["buy"]);
        Assert.Equal([new ServerFunctionAccess(null, null)], store["refund"]);
        Assert.Empty(open["browse"]);
        Assert.Equal([new ServerFunctionAccess(null, null), new ServerFunctionAccess(null, "buyer")], open["buy"]);
        var anonymous = Group(assembly, "Shop.PublicStoreFunctions").Routes.Concat(Group(assembly, "Shop.StoreFunctions").Routes).Where(route => route.Anonymous);
        Assert.Equal(["browse"], anonymous.Select(route => route.Name));
        Assert.False(Group(assembly, "Shop.StoreFunctions").Routes.Single(route => route.Name == "browse").Anonymous);
    }

    [Fact]
    [Trait("AC", "FUNCTIONS-29")]
    public void FunctionsWithoutAnAccessRuleAreReported()
    {
        const string open = """
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Authorization;
            namespace Shop;
            public interface IStore { Task BrowseAsync(); [ServerFunction("pay")] Task BuyAsync(int id); }
            public sealed class Store : IStore
            {
                public Task BrowseAsync() => Task.CompletedTask;
                public Task BuyAsync(int id) => Task.CompletedTask;
            }
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder) => Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IStore, Store>(builder, "store");
            }
            """;
        var opened = Build("using Aioros.Functions;\n" + open);
        var guarded = new[]
        {
            open.Replace("public interface IStore", "[Authorize] public interface IStore", StringComparison.Ordinal),
            open.Replace("Task BrowseAsync(); [ServerFunction(\"pay\")]", "[AllowAnonymous] Task BrowseAsync(); [Authorize] [ServerFunction(\"pay\")]", StringComparison.Ordinal),
            open.Replace("public sealed class Store", "[AllowAnonymous] public sealed class Store", StringComparison.Ordinal),
            open.Replace("public Task BrowseAsync() =>", "[Authorize] public Task BrowseAsync() =>", StringComparison.Ordinal).Replace("public Task BuyAsync(int id) =>", "[AllowAnonymous] public Task BuyAsync(int id) =>", StringComparison.Ordinal),
        }.Select(source => Build("using Aioros.Functions;\n" + source)).ToList();
        var legacy = Build("""
            using System.Threading.Tasks;
            using Aioros.Functions;
            namespace Shop;
            [ServerFunctions("legacy")]
            public interface ILegacy { Task RunAsync(); }
            """);

        var warnings = opened.Diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).ToList();
        Assert.Equal(["AIOROS046", "AIOROS046"], warnings.Select(diagnostic => diagnostic.Id));
        Assert.All(warnings, diagnostic => Assert.Equal(Microsoft.CodeAnalysis.DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Equal(
            "'Shop.Store.BrowseAsync' is a public HTTP endpoint (/_sf/store/browse) that anyone can call without signing in, because neither it nor its implementation or interface has an access rule; add [Authorize] to its implementation or the method, or [AllowAnonymous] if anyone may call it",
            warnings[0].GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Contains("(/_sf/store/pay)", warnings[1].GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Equal(["BrowseAsync", "BuyAsync"], warnings.Select(diagnostic => diagnostic.Location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString(diagnostic.Location.SourceSpan)));
        Assert.Equal(2, Group(opened.Load(), "Shop.StoreFunctions").Routes.Length);
        Assert.All(guarded, result => Assert.Empty(result.Diagnostics));
        var unregistered = Assert.Single(legacy.Diagnostics);
        Assert.Equal(("AIOROS046", "RunAsync"), (unregistered.Id, unregistered.Location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString(unregistered.Location.SourceSpan)));
        Assert.StartsWith("'Shop.ILegacy.RunAsync' is a public HTTP endpoint (/_sf/legacy/run)", unregistered.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "FUNCTIONS-34")]
    public void AFunctionWithoutAnAccessRuleFollowsTheClientSwitch()
    {
        const string open = """
            using System.Threading.Tasks;
            namespace Shop;
            public interface IStore { Task BrowseAsync(); [ServerFunction("pay")] Task BuyAsync(int id); }
            public sealed class Store : IStore
            {
                public Task BrowseAsync() => Task.CompletedTask;
                public Task BuyAsync(int id) => Task.CompletedTask;
            }
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder) => Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IStore, Store>(builder, "store");
            }
            """;
        var strict = Build(("AiorosClient", "true"), "using Aioros.Functions;\n" + open);
        var lowered = Build(("AiorosClient", "false"), "using Aioros.Functions;\n" + open);
        var unset = Build("using Aioros.Functions;\n" + open);

        static (string, Microsoft.CodeAnalysis.DiagnosticSeverity, string, int)[] Reported(GeneratorResult result) =>
            [.. result.Diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).Select(diagnostic => (diagnostic.Id, diagnostic.Severity, diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), diagnostic.Location.SourceSpan.Start))];

        var errors = Reported(strict);
        Assert.Equal(2, errors.Length);
        Assert.All(errors, error => Assert.Equal(("AIOROS046", Microsoft.CodeAnalysis.DiagnosticSeverity.Error), (error.Item1, error.Item2)));
        Assert.Equal(errors.Select(error => (error.Item1, Microsoft.CodeAnalysis.DiagnosticSeverity.Warning, error.Item3, error.Item4)), Reported(lowered));
        Assert.Equal(Reported(lowered), Reported(unset));
        Assert.Equal(Group(unset.Load(), "Shop.StoreFunctions").Routes.Select(route => route.Name), Group(strict.Load(), "Shop.StoreFunctions").Routes.Select(route => route.Name));
    }

    [Fact]
    [Trait("AC", "FUNCTIONS-32")]
    public void AnAuthorizeOverriddenBesideItOrFromFartherAwayIsReported()
    {
        const string store = """
            using System.Threading.Tasks;
            using Aioros.Functions;
            using Microsoft.AspNetCore.Authorization;
            namespace Shop;
            public interface IStore { Task BrowseAsync(); [ServerFunction("pay")] Task BuyAsync(int id); }
            public sealed class Store : IStore
            {
                public Task BrowseAsync() => Task.CompletedTask;
                public Task BuyAsync(int id) => Task.CompletedTask;
            }
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder) => Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IStore, Store>(builder, "store");
            }
            """;
        static string Shape(params (string From, string To)[] changes) => changes.Aggregate(store, (source, change) => source.Replace(change.From, change.To, StringComparison.Ordinal));
        var byClass = Build(Shape(("public sealed class Store", "[AllowAnonymous] public sealed class Store"), ("public Task BuyAsync(int id) =>", "[Authorize] public Task BuyAsync(int id) =>")));
        var byInterface = Build(Shape(("public interface IStore", "[AllowAnonymous] public interface IStore"), ("public sealed class Store", "[Authorize(Roles = \"staff\")] public sealed class Store")));
        var byInterfaceMethod = Build(Shape(("[ServerFunction(\"pay\")] Task BuyAsync", "[AllowAnonymous] [ServerFunction(\"pay\")] Task BuyAsync"), ("public Task BuyAsync(int id) =>", "[Authorize] public Task BuyAsync(int id) =>"), ("public Task BrowseAsync() =>", "[AllowAnonymous] public Task BrowseAsync() =>")));
        var beside = Build(Shape(("public Task BuyAsync(int id) =>", "[Authorize] [AllowAnonymous] public Task BuyAsync(int id) =>"), ("public Task BrowseAsync() =>", "[AllowAnonymous] public Task BrowseAsync() =>")));
        var fromBase = Build(Shape(("public sealed class Store : IStore", "[AllowAnonymous] public abstract class OpenBase { }\n[Authorize] public sealed class Store : OpenBase, IStore")));
        var nearer = Build(Shape(("public sealed class Store", "[Authorize] public sealed class Store"), ("public Task BuyAsync(int id) =>", "[AllowAnonymous] public Task BuyAsync(int id) =>")));
        static string Text(Microsoft.CodeAnalysis.Diagnostic diagnostic) => diagnostic.Location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString(diagnostic.Location.SourceSpan);

        var overridden = Assert.Single(byClass.Diagnostics);
        Assert.Equal(("AIOROS056", Microsoft.CodeAnalysis.DiagnosticSeverity.Warning, "Authorize"), (overridden.Id, overridden.Severity, Text(overridden)));
        Assert.Equal(
            "[Authorize] on 'Shop.Store.BuyAsync' is overridden by [AllowAnonymous] on 'Shop.Store', which is farther away, so anyone can call 'Shop.IStore.BuyAsync' (/_sf/store/pay) without signing in; remove that [AllowAnonymous] and put it on the methods anyone may call, or remove this [Authorize] if the function is meant to be open",
            overridden.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        var route = Group(byClass.Load(), "Shop.StoreFunctions").Routes.Single(route => route.Name == "pay");
        Assert.True(route.Anonymous);
        Assert.Empty(route.Access);
        var fromInterface = Assert.Single(byInterface.Diagnostics);
        Assert.Equal(("AIOROS056", "Authorize(Roles = \"staff\")"), (fromInterface.Id, Text(fromInterface)));
        Assert.StartsWith("[Authorize] on 'Shop.Store' is overridden by [AllowAnonymous] on 'Shop.IStore', which is farther away", fromInterface.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        var fromInterfaceMethod = Assert.Single(byInterfaceMethod.Diagnostics);
        Assert.StartsWith("[Authorize] on 'Shop.Store.BuyAsync' is overridden by [AllowAnonymous] on 'Shop.IStore.BuyAsync', which is farther away, so anyone can call 'Shop.IStore.BuyAsync' (/_sf/store/pay)", fromInterfaceMethod.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        var both = Assert.Single(beside.Diagnostics);
        Assert.StartsWith("[Authorize] on 'Shop.Store.BuyAsync' is overridden by [AllowAnonymous] beside it on 'Shop.Store.BuyAsync', so anyone can call 'Shop.IStore.BuyAsync' (/_sf/store/pay)", both.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.True(Group(beside.Load(), "Shop.StoreFunctions").Routes.Single(route => route.Name == "pay").Anonymous);
        var inherited = Assert.Single(fromBase.Diagnostics);
        Assert.StartsWith("[Authorize] on 'Shop.Store' is overridden by [AllowAnonymous] on 'Shop.OpenBase', which is farther away", inherited.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Empty(nearer.Diagnostics);
    }

    [Fact]
    [Trait("AC", "FUNCTIONS-33")]
    public void AFunctionsInheritedAndDerivedAccessRulesAreRead()
    {
        var result = new GeneratorHarness().Source(Inheritable).Source("""
            using System;
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Authorization;
            namespace Shop;
            public sealed class AuditorsAttribute : AuthorizeAttribute { public AuditorsAttribute(string role) : base("audit") { Roles = role; } }
            public sealed class OpenToAllAttribute : AllowAnonymousAttribute { }
            [AttributeUsage(AttributeTargets.Class, Inherited = false)] public sealed class HereOnlyAttribute : AuthorizeAttribute { }
            public interface IStore { Task ListAsync(); Task CountAsync(); [Auditors("lead")] Task AuditAsync(); Task BrowseAsync(); }
            public interface IDesk { Task OpenAsync(); }
            [Authorize(Roles = "admin")]
            public abstract class Admins
            {
                [Authorize(Roles = "counter")] public virtual Task CountAsync() => Task.CompletedTask;
            }
            public sealed class Store : Admins, IStore
            {
                public Task ListAsync() => Task.CompletedTask;
                public override Task CountAsync() => Task.CompletedTask;
                public Task AuditAsync() => Task.CompletedTask;
                [OpenToAll] public Task BrowseAsync() => Task.CompletedTask;
            }
            [HereOnly] public abstract class Local { }
            public sealed class Desk : Local, IDesk { public Task OpenAsync() => Task.CompletedTask; }
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder)
                {
                    Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IStore, Store>(builder);
                    Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IDesk, Desk>(builder);
                }
            }
            """).Run();
        var routes = Group(result.Load(), "Shop.StoreFunctions").Routes.ToDictionary(route => route.Name);

        Assert.Equal([new ServerFunctionAccess(null, "admin")], routes["list"].Access);
        Assert.Equal([new ServerFunctionAccess(null, "admin"), new ServerFunctionAccess(null, "counter")], routes["count"].Access);
        Assert.Equal([new ServerFunctionAccess("audit", "lead"), new ServerFunctionAccess(null, "admin")], routes["audit"].Access);
        Assert.True(routes["browse"].Anonymous);
        Assert.Empty(routes["browse"].Access);
        var open = Assert.Single(result.Diagnostics);
        Assert.Equal("AIOROS046", open.Id);
        Assert.StartsWith("'Shop.Desk.OpenAsync' is a public HTTP endpoint (/_sf/desk/open)", open.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "FUNCTIONS-30")]
    public async Task TheFixAddsAuthorizeToTheImplementationAsync()
    {
        const string open = """
            using System.Threading.Tasks;
            namespace Shop;
            public interface IStore { Task BrowseAsync(); Task BuyAsync(int id); }
            public sealed class Store : IStore
            {
                public Task BrowseAsync() => Task.CompletedTask;
                public Task BuyAsync(int id) => Task.CompletedTask;
            }
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder) => Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IStore, Store>(builder);
            }
            """;
        var fix = new Aioros.CodeFixes.Access.AuthorizeFix();
        var warning = Build(open).Diagnostics.First(diagnostic => diagnostic.Id == "AIOROS046");
        var withUsing = "using Microsoft.AspNetCore.Authorization;\n" + open;

        var fixedSource = await CodeFixRunner.ApplyAsync(fix, warning);
        var fixedWithUsing = await CodeFixRunner.ApplyAsync(fix, Build(withUsing).Diagnostics.First(diagnostic => diagnostic.Id == "AIOROS046"));

        Assert.Equal(Aioros.CodeFixes.Access.AuthorizeFix.Id, Assert.Single(fix.FixableDiagnosticIds));
        Assert.Contains("using Microsoft.AspNetCore.Authorization;", fixedSource, StringComparison.Ordinal);
        Assert.Contains("[Authorize]\npublic sealed class Store : IStore", fixedSource.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Empty(Build(fixedSource).Diagnostics);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(fixedWithUsing, "using Microsoft\\.AspNetCore\\.Authorization;"));
        Assert.Empty(Build(fixedWithUsing).Diagnostics);
    }

    [Fact]
    [Trait("AC", "GENERATOR-25")]
    public void RegistrationsOfUnusableTypesAreReported()
    {
        var result = Build("""
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Builder;
            namespace Shop;
            public class Plain { public Task RunAsync() => Task.CompletedTask; }
            public interface IRepository<T> { Task<T> FindAsync(int id); }
            [Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class Repository : IRepository<int> { public Task<int> FindAsync(int id) => Task.FromResult(id); }
            public interface IConverter { Task<T> ConvertAsync<T>(string text); }
            [Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class Converter : IConverter { public Task<T> ConvertAsync<T>(string text) => Task.FromResult(default(T)!); }
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder)
                {
                    builder.AddServerFunction<Plain, Plain>();
                    builder.AddServerFunction<IRepository<int>, Repository>();
                    builder.AddServerFunction<IConverter, Converter>();
                }
            }
            """);

        var reported = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS009").Select(diagnostic => diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)).ToList();

        Assert.Equal(3, reported.Count);
        Assert.Contains(reported, message => message.Contains("'Shop.Plain'", StringComparison.Ordinal) && message.Contains("not an interface", StringComparison.Ordinal));
        Assert.Contains(reported, message => message.Contains("'Shop.IRepository<int>'", StringComparison.Ordinal) && message.Contains("generic", StringComparison.Ordinal));
        Assert.Contains(reported, message => message.Contains("'Shop.IConverter'", StringComparison.Ordinal) && message.Contains("ConvertAsync", StringComparison.Ordinal));
        Assert.Empty(Registry(result.Load()));
    }

    [Fact]
    [Trait("AC", "GENERATOR-26")]
    public void GroupsThatAreNotConstantOrCollideAreReported()
    {
        var result = Build("""
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Builder;
            namespace Shop;
            public interface IOrders { Task RunAsync(); }
            [Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class Orders : IOrders { public Task RunAsync() => Task.CompletedTask; }
            public interface ICarts { Task RunAsync(); }
            [Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class Carts : ICarts { public Task RunAsync() => Task.CompletedTask; }
            public interface IStock { Task RunAsync(); }
            [Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class Stock : IStock { public Task RunAsync() => Task.CompletedTask; }
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder, string name)
                {
                    builder.AddServerFunction<IOrders, Orders>("orders");
                    builder.AddServerFunction<IOrders, Orders>("sales");
                    builder.AddServerFunction<ICarts, Carts>("stock");
                    builder.AddServerFunction<IStock, Stock>();
                    builder.AddServerFunction<IStock, Stock>(name);
                }
            }
            """);

        var reported = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS009").Select(diagnostic => diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)).ToList();

        Assert.Equal(3, reported.Count);
        Assert.Contains(reported, message => message.Contains("'Shop.IOrders'", StringComparison.Ordinal) && message.Contains("'orders' and 'sales'", StringComparison.Ordinal));
        Assert.Contains(reported, message => message.Contains("'Shop.IStock'", StringComparison.Ordinal) && message.Contains("constant", StringComparison.Ordinal));
        Assert.Contains(reported, message => message.Contains("'stock'", StringComparison.Ordinal) && message.Contains("'Shop.ICarts'", StringComparison.Ordinal) && message.Contains("'Shop.IStock'", StringComparison.Ordinal));
    }

    private static readonly int[] Values = [1, 2, 3];

    private const string Accounts = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using System.Threading;
        using System.Threading.Tasks;
        namespace Shop;
        public interface IAccounts
        {
            Task<string> OpenAsync(string kind);
            Task CloseAsync(string kind, CancellationToken cancellationToken);
        }
        [Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class Accounts : IAccounts
        {
            public Task<string> OpenAsync(string kind) => kind switch
            {
                "ok" => Task.FromResult("opened"),
                "validation" => throw new ValidationException(new ValidationResult("A name is required.", ["Name"]), null, null),
                "missing" => throw new KeyNotFoundException("No such account."),
                "refused" => throw new UnauthorizedAccessException("Owners only."),
                "cancelled" => throw new OperationCanceledException(),
                "late" => LateAsync(),
                _ => throw new ArgumentException("secret detail"),
            };
            public Task CloseAsync(string kind, CancellationToken cancellationToken) => OpenAsync(kind);
            private static async Task<string> LateAsync()
            {
                await Task.Yield();
                throw new InvalidOperationException("secret detail");
            }
        }
        public static class Setup
        {
            public static void Compose(Aioros.Hosting.Builder builder) => Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IAccounts, Accounts>(builder);
        }
        """;

    private const string Catalog = """
        using System.Collections.Generic;
        using System.Text.Json.Serialization;
        using System.Threading.Tasks;
        namespace Shop;
        public enum Size { Small, Large = 3 }
        [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
        [JsonDerivedType(typeof(Pen), "pen")]
        [JsonDerivedType(typeof(Ink), "ink")]
        public abstract record Product(string Name);
        public sealed record Pen(string Name, string Color) : Product(Name);
        public sealed record Ink(string Name, int Milliliters) : Product(Name);
        public sealed record Basket(IReadOnlyList<Product> Items, Dictionary<string, int> Counts, Size Size, decimal? Discount, string? Note);
        public interface ICatalog
        {
            Task<Basket> FillAsync(Basket basket, Size size, int? limit, string? coupon);
            Task<Product?> FindAsync(string name);
            Task<int> CountAsync(int[] values);
        }
        [Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class Catalog : ICatalog
        {
            public Task<Basket> FillAsync(Basket basket, Size size, int? limit, string? coupon) =>
                Task.FromResult(basket with { Items = [.. basket.Items, new Ink("blue", limit ?? 30)], Size = size, Note = coupon ?? "none" });
            public Task<Product?> FindAsync(string name) => Task.FromResult<Product?>(name == "pen" ? new Pen("pen", "red") : null);
            public Task<int> CountAsync(int[] values) => Task.FromResult(values.Length);
        }
        public static class Setup
        {
            public static void Compose(Aioros.Hosting.Builder builder) => Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<ICatalog, Catalog>(builder);
        }
        """;

    [Fact]
    [Trait("AC", "FUNCTIONS-12")]
    public async Task TheInProcessCallerFailsAsTheClientWouldAsync()
    {
        var result = Build(Accounts);
        var assembly = result.Load();
        var group = Group(assembly, "Shop.AccountsFunctions");
        var accounts = assembly.GetType("Shop.IAccounts")!;
        var caller = group.InProcess!(Activator.CreateInstance(assembly.GetType("Shop.Accounts")!)!);
        async Task<Exception?> OpenAsync(string kind) => await Record.ExceptionAsync(() => (Task)accounts.GetMethod("OpenAsync")!.Invoke(caller, [kind])!);
        async Task<Exception?> CloseAsync(string kind) => await Record.ExceptionAsync(() => (Task)accounts.GetMethod("CloseAsync")!.Invoke(caller, [kind, CancellationToken.None])!);

        var opened = (Task<string>)accounts.GetMethod("OpenAsync")!.Invoke(caller, ["ok"])!;

        Assert.Empty(result.Diagnostics);
        Assert.Equal(("AccountsInProcess", "opened"), (caller.GetType().Name, await opened));
        Assert.Equal(["Name"], Assert.IsType<System.ComponentModel.DataAnnotations.ValidationException>(await OpenAsync("validation")).ValidationResult.MemberNames);
        Assert.Equal("No such account.", Assert.IsType<KeyNotFoundException>(await OpenAsync("missing")).Message);
        Assert.Equal("Owners only.", Assert.IsType<UnauthorizedAccessException>(await CloseAsync("refused")).Message);
        Assert.IsType<OperationCanceledException>(await OpenAsync("cancelled"));
        foreach (var failure in new[] { await OpenAsync("other"), await OpenAsync("late"), await CloseAsync("other") })
        {
            var failed = Assert.IsType<InvalidOperationException>(failure);
            Assert.Equal("The server function failed.", failed.Message);
            Assert.Contains("secret detail", failed.InnerException!.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    [Trait("AC", "FUNCTIONS-14")]
    public async Task ArgumentsAndResultsUseEmittedCodeAsync()
    {
        var result = Build(Catalog);
        var assembly = result.Load();
        var group = Group(assembly, "Shop.CatalogFunctions");
        var service = Activator.CreateInstance(assembly.GetType("Shop.Catalog")!)!;
        var routes = group.Routes.ToDictionary(route => route.Name);
        using var fill = JsonDocument.Parse("""{"basket":{"items":[{"kind":"pen","name":"pen","color":"red"}],"counts":{"pen":1},"size":0,"discount":null,"note":null},"size":3}""");
        using var find = JsonDocument.Parse("""{"name":"nothing"}""");

        var filled = await routes["fill"].Invoke(service, fill.RootElement, CancellationToken.None);
        var missing = await routes["find"].Invoke(service, find.RootElement, CancellationToken.None);
        var server = new Recorder();
        var client = group.Client(new HttpClient(server) { BaseAddress = new Uri("http://app.test") });
        var catalog = assembly.GetType("Shop.ICatalog")!;
        var sent = (Task)catalog.GetMethod("FillAsync")!.Invoke(client, [filled, Enum.ToObject(assembly.GetType("Shop.Size")!, 3), 5, null])!;
        await sent;
        var found = (Task)catalog.GetMethod("FindAsync")!.Invoke(client, ["nothing"])!;
        await found;
        var counted = (Task<int>)catalog.GetMethod("CountAsync")!.Invoke(client, [Values])!;

        Assert.Empty(result.Diagnostics);
        Assert.Equal(
            """{"items":[{"kind":"pen","name":"pen","color":"red"},{"kind":"ink","name":"blue","milliliters":30}],"counts":{"pen":1},"size":3,"discount":null,"note":"none"}""",
            Json(routes["fill"].Write!, filled));
        Assert.Null(missing);
        Assert.Equal("null", Json(routes["find"].Write!, missing));
        Assert.Equal(
            """{"basket":{"items":[{"kind":"pen","name":"pen","color":"red"},{"kind":"ink","name":"blue","milliliters":30}],"counts":{"pen":1},"size":3,"discount":null,"note":"none"},"size":3,"limit":5,"coupon":null}""",
            server.Requests[0].Body);
        Assert.Equal(Json(routes["fill"].Write!, filled), Json(routes["fill"].Write!, sent.GetType().GetProperty("Result")!.GetValue(sent)));
        Assert.Null(found.GetType().GetProperty("Result")!.GetValue(found));
        Assert.Equal(("""{"values":[1,2,3]}""", 3), (server.Requests[2].Body, await counted));
        var generated = string.Join("\n", result.Sources.Where(source => source.StartsWith("// <auto-generated/>", StringComparison.Ordinal)));
        Assert.Contains("AiorosFunctionData.R", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("JsonSerializer", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("System.Reflection", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("ReadFromJson", generated, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "FUNCTIONS-15")]
    public void FunctionDataTheGeneratedCodeCannotSendIsReported()
    {
        var result = Build("""
            using System.Threading.Tasks;
            namespace Shop;
            public abstract record Shape(string Name);
            public sealed record Drawing(Shape Shape);
            public interface IDrawings { Task<Drawing> DrawAsync(string name); Task SaveAsync(object drawing); Task<int> CountAsync(); }
            [Microsoft.AspNetCore.Authorization.AllowAnonymous] public sealed class Drawings : IDrawings
            {
                public Task<Drawing> DrawAsync(string name) => Task.FromResult(new Drawing(null!));
                public Task SaveAsync(object drawing) => Task.CompletedTask;
                public Task<int> CountAsync() => Task.FromResult(0);
            }
            public static class Setup
            {
                public static void Compose(Aioros.Hosting.Builder builder) => Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IDrawings, Drawings>(builder);
            }
            """);

        var reported = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS015").Select(diagnostic => diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)).ToList();

        Assert.Equal(2, reported.Count);
        Assert.Contains(reported, message => message.Contains("'Shop.IDrawings.DrawAsync'", StringComparison.Ordinal) && message.Contains("'Drawing.Shape' is 'Shop.Shape', an abstract type", StringComparison.Ordinal) && message.Contains("[JsonDerivedType", StringComparison.Ordinal));
        Assert.Contains(reported, message => message.Contains("'Shop.IDrawings.SaveAsync'", StringComparison.Ordinal) && message.Contains("'object'", StringComparison.Ordinal));
        Assert.All(result.Diagnostics, diagnostic => Assert.Equal("AIOROS015", diagnostic.Id));
    }

    private static string Json(Action<Utf8JsonWriter, object?> write, object? value)
    {
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            write(writer, value);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static GeneratorResult Build(params string[] sources) => Build(null, sources);

    private static GeneratorResult Build((string Name, string Value)? property, params string[] sources)
    {
        var harness = new GeneratorHarness().Source(Hosting);
        if (property is var (name, value))
        {
            harness.Property(name, value);
        }

        foreach (var source in sources)
        {
            harness.Source(source);
        }

        return harness.Run();
    }

    private static ServerFunctionGroup Group(Assembly assembly, string type) =>
        (ServerFunctionGroup)assembly.GetType(type)!.GetProperty("Group")!.GetValue(null)!;

    private static ImmutableArray<ServerFunctionGroup> Registry(Assembly assembly) =>
        (ImmutableArray<ServerFunctionGroup>)assembly.GetType("Aioros.Generated.AiorosFunctions")!.GetProperty("All")!.GetValue(null)!;

    private sealed class Recorder : HttpMessageHandler
    {
        private static string Fill(string body)
        {
            using var sent = JsonDocument.Parse(body);
            return sent.RootElement.GetProperty("basket").GetRawText();
        }

        public List<((string, string, string, string) Head, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(((request.Method.Method, request.RequestUri!.AbsolutePath, request.Headers.GetValues("X-Aioros-Fn").Single(), request.Headers.GetValues("X-Aioros-Contract").Single()), body));
            var path = request.RequestUri.AbsolutePath;
            var answer = path.EndsWith("/create", StringComparison.Ordinal) ? "{\"product\":\"pen\",\"quantity\":4}"
                : path.EndsWith("/fill", StringComparison.Ordinal) ? Fill(body)
                : path.EndsWith("/find", StringComparison.Ordinal) ? "null"
                : path.EndsWith("/count", StringComparison.Ordinal) ? "3"
                : null;
            return answer is null
                ? new HttpResponseMessage(HttpStatusCode.NoContent)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
        }
    }
}
