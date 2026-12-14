namespace Aioros.Generators.Tests.Pages;

public sealed class PageAccessGeneratorTests
{
    private const string Authorization = """
        namespace Microsoft.AspNetCore.Authorization
        {
            public interface IAuthorizeData { string? Policy { get; set; } string? Roles { get; set; } string? AuthenticationSchemes { get; set; } }
            public interface IAllowAnonymous { }

            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
            public class AuthorizeAttribute : System.Attribute, IAuthorizeData
            {
                public AuthorizeAttribute() { }
                public AuthorizeAttribute(string policy) => Policy = policy;
                public string? Policy { get; set; }
                public string? Roles { get; set; }
                public string? AuthenticationSchemes { get; set; }
            }

            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method, Inherited = true)]
            public class AllowAnonymousAttribute : System.Attribute, IAllowAnonymous { }
        }
        """;

    private const string Models = """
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

            public sealed class AllowAnonymousAttribute : System.Attribute { }
        }

        namespace App.Models
        {
            [Microsoft.AspNetCore.Authorization.Authorize]
            public sealed class ShellModel { }

            [Microsoft.AspNetCore.Authorization.Authorize("admins", Roles = "owner")]
            public sealed class AdminModel { }

            [Microsoft.AspNetCore.Authorization.AllowAnonymous]
            public sealed class LoginModel { }

            public sealed class OpenModel { }
        }
        """;

    [Fact]
    [Trait("AC", "ACCESS-01")]
    public void AccessRulesComeFromTheLayoutAndPageModels()
    {
        var pages = new GeneratorHarness()
            .Source(Models)
            .Xaml("Pages/(app)/Layout.axaml", "<ContentControl />", "ShellModel")
            .Xaml("Pages/(app)/admin/Page.axaml", "<TextBlock />", "AdminModel")
            .Xaml("Pages/(app)/login/Page.axaml", "<TextBlock />", "LoginModel")
            .Xaml("Pages/open/Page.axaml", "<TextBlock />", "OpenModel")
            .Run()
            .Pages(out _)
            .ToDictionary(page => page.Route);

        Assert.Equal([new Aioros.Pages.PageAccess(null, null), new Aioros.Pages.PageAccess("admins", "owner")], pages["/admin"].Access);
        Assert.Empty(pages["/login"].Access);
        Assert.Empty(pages["/open"].Access);
    }

    [Fact]
    [Trait("AC", "ACCESS-04")]
    public void AccessRulesComeFromTheLoaders()
    {
        var result = new GeneratorHarness()
            .Source(Models)
            .Source("""
                namespace App.Models
                {
                    public sealed record Shell(string User);
                    public sealed record Report(string Name);
                    public sealed class LoadedShellModel(Shell shell) { public Shell Shell { get; } = shell; }
                    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "staff")]
                    public sealed class ReportModel(Report report) { public Report Report { get; } = report; }
                    public sealed class WelcomeModel(Report report) { public Report Report { get; } = report; }
                }
                """)
            .Source(Loader("ShellLoader", "Shell", "[Microsoft.AspNetCore.Authorization.Authorize]"), "Pages/(app)/Layout.Loader.cs")
            .Source(Loader("ReportLoader", "Report", "[Microsoft.AspNetCore.Authorization.Authorize(\"admins\", Roles = \"owner\")]"), "Pages/(app)/reports/Page.Loader.cs")
            .Source(Loader("WelcomeLoader", "Report", "[Microsoft.AspNetCore.Authorization.AllowAnonymous]"), "Pages/(app)/welcome/Page.Loader.cs")
            .Xaml("Pages/(app)/Layout.axaml", "<ContentControl />", "LoadedShellModel")
            .Xaml("Pages/(app)/reports/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/(app)/welcome/Page.axaml", "<TextBlock />", "WelcomeModel")
            .Xaml("Pages/(app)/plain/Page.axaml", "<TextBlock />", "OpenModel")
            .Run();
        var pages = result.Pages(out _).ToDictionary(page => page.Route);

        Assert.Empty(result.Diagnostics);
        Assert.Equal([new Aioros.Pages.PageAccess(null, null), new Aioros.Pages.PageAccess("admins", "owner"), new Aioros.Pages.PageAccess(null, "staff")], pages["/reports"].Access);
        Assert.Equal([new Aioros.Pages.PageAccess(null, null)], pages["/plain"].Access);
        Assert.Empty(pages["/welcome"].Access);
        Assert.True(pages["/welcome"].AllowAnonymous);
        Assert.False(pages["/reports"].AllowAnonymous);
    }

    [Fact]
    [Trait("AC", "ACCESS-10")]
    public void InheritedAndDerivedAccessRulesAreReadAsAspNetCoreReadsThem()
    {
        var result = new GeneratorHarness()
            .Source(Authorization)
            .Source("""
                using System;
                using Microsoft.AspNetCore.Authorization;
                namespace App
                {
                    [Authorize(Roles = "staff")] public abstract class StaffBase { }
                    public sealed class StaffOnlyAttribute : AuthorizeAttribute { public StaffOnlyAttribute() { Roles = "staff"; } }
                    public sealed class AuditorsAttribute : AuthorizeAttribute { public AuditorsAttribute(string role) : base("audit") => Roles = role; }
                    public sealed class OpenToAllAttribute : AllowAnonymousAttribute { }
                    [AttributeUsage(AttributeTargets.Class, Inherited = false)] public sealed class HereOnlyAttribute : AuthorizeAttribute { }
                    [HereOnly] public abstract class HereOnlyBase { }
                }

                namespace App.Models
                {
                    public sealed record Shell(string User);
                    public sealed record Report(string Name);
                    public sealed class ShellModel(Shell shell) { public Shell Shell { get; } = shell; }
                    public sealed class ReportModel(Report report) { public Report Report { get; } = report; }
                }

                namespace App.Views
                {
                    public partial class Recent { }
                }
                """)
            .Source(Loader("BasedLoader", "Report", string.Empty).Replace("public sealed class BasedLoader :", "public sealed class BasedLoader : App.StaffBase,", StringComparison.Ordinal), "Pages/based/Page.Loader.cs")
            .Source(Loader("CustomLoader", "Report", "[App.StaffOnly]"), "Pages/custom/Page.Loader.cs")
            .Source(Loader("AuditLoader", "Report", "[App.Auditors(\"lead\")]"), "Pages/audit/Page.Loader.cs")
            .Source(Loader("ShellLoader", "Shell", string.Empty).Replace("public sealed class ShellLoader :", "public sealed class ShellLoader : App.StaffBase,", StringComparison.Ordinal), "Pages/(app)/Layout.Loader.cs")
            .Source(Loader("WelcomeLoader", "Report", "[App.OpenToAll]"), "Pages/(app)/welcome/Page.Loader.cs")
            .Source(Loader("LocalLoader", "Report", string.Empty).Replace("public sealed class LocalLoader :", "public sealed class LocalLoader : App.HereOnlyBase,", StringComparison.Ordinal), "Pages/(app)/local/Page.Loader.cs")
            .Source(Loader("RecentLoader", "Report", "[App.StaffOnly]"), "Views/Recent.Loader.cs")
            .Xaml("Pages/based/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/custom/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/audit/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/(app)/Layout.axaml", "<ContentControl />", "ShellModel")
            .Xaml("Pages/(app)/welcome/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/(app)/local/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Views/Recent.axaml", "<TextBlock />", "ReportModel", " x:Class=\"App.Views.Recent\"")
            .Xaml("Pages/home/Page.axaml", "<v:Recent />", extra: " xmlns:v=\"using:App.Views\"")
            .Run();
        var pages = result.Pages(out _).ToDictionary(page => page.Route);

        Assert.Empty(result.Diagnostics);
        Assert.Equal([new Aioros.Pages.PageAccess(null, "staff")], pages["/based"].Access);
        Assert.Equal([new Aioros.Pages.PageAccess(null, "staff")], pages["/custom"].Access);
        Assert.Equal([new Aioros.Pages.PageAccess("audit", "lead")], pages["/audit"].Access);
        Assert.Equal([new Aioros.Pages.PageAccess(null, "staff")], pages["/local"].Access);
        Assert.True(pages["/welcome"].AllowAnonymous);
        Assert.Empty(pages["/welcome"].Access);
        Assert.Equal([new Aioros.Pages.PageAccess(null, "staff")], pages["/home"].Views[0].View.Access);
    }

    [Fact]
    [Trait("AC", "ACCESS-11")]
    public void AnAccessRuleTheBuildCannotReadStopsTheBuild()
    {
        const string Computed = """
            using Microsoft.AspNetCore.Authorization;
            namespace App
            {
                public sealed class ComputedAttribute : AuthorizeAttribute { public ComputedAttribute() { Roles = string.Join(",", "a", "b"); } }
                public sealed class OwnDataAttribute : System.Attribute, IAuthorizeData { public string? Policy { get; set; } public string? Roles { get; set; } public string? AuthenticationSchemes { get; set; } }
            }
            """;
        var pages = new GeneratorHarness()
            .Library("Rules", Authorization + "\nnamespace Rules { public sealed class ExternalAttribute : Microsoft.AspNetCore.Authorization.AuthorizeAttribute { public ExternalAttribute() { Roles = \"x\"; } } }", Libraries.Framework)
            .Source(Computed)
            .Source("""
                namespace App.Models
                {
                    public sealed record Report(string Name);
                    public sealed class ReportModel(Report report) { public Report Report { get; } = report; }
                    [App.OwnData] public sealed class RecentModel(Report report) { public Report Report { get; } = report; }
                }

                namespace App.Views
                {
                    public partial class Recent { }
                }
                """)
            .Source(Loader("ReportLoader", "Report", "[App.Computed]"), "Pages/reports/Page.Loader.cs")
            .Source(Loader("ExternalLoader", "Report", "[Rules.External]"), "Pages/external/Page.Loader.cs")
            .Source(Loader("NamedLoader", "Report", "[Rules.External(Policy = null, Roles = \"lib\", AuthenticationSchemes = null)]"), "Pages/named/Page.Loader.cs")
            .Source(Loader("RecentLoader", "Report", string.Empty), "Views/Recent.Loader.cs")
            .Xaml("Pages/reports/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/external/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/named/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Views/Recent.axaml", "<TextBlock />", "RecentModel", " x:Class=\"App.Views.Recent\"")
            .Xaml("Pages/home/Page.axaml", "<v:Recent />", extra: " xmlns:v=\"using:App.Views\"")
            .Run();
        var functions = new GeneratorHarness()
            .Source(Functions.ServerFunctionGeneratorTests.Inheritable)
            .Source(Computed.Replace("using Microsoft.AspNetCore.Authorization;", "using Microsoft.AspNetCore.Authorization;\nusing System.Threading.Tasks;", StringComparison.Ordinal))
            .Source("""
                using System.Threading.Tasks;
                namespace Shop;
                public interface IStore { Task BuyAsync(); }
                [App.Computed] public sealed class Store : IStore { public Task BuyAsync() => Task.CompletedTask; }
                public static class Setup
                {
                    public static void Compose(Aioros.Hosting.Builder builder) => Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IStore, Store>(builder);
                }
                """)
            .Run();
        static string Text(Microsoft.CodeAnalysis.Diagnostic diagnostic) => diagnostic.Location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString(diagnostic.Location.SourceSpan);
        var registry = pages.Pages(out _).ToDictionary(page => page.Route);
        var unreadable = pages.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS058").OrderBy(diagnostic => Text(diagnostic), StringComparer.Ordinal).ToList();

        Assert.Equal(["App.Computed", "App.OwnData", "Rules.External"], unreadable.Select(Text));
        Assert.All(unreadable.Concat(functions.Diagnostics), diagnostic => Assert.Equal(Microsoft.CodeAnalysis.DiagnosticSeverity.Error, diagnostic.Severity));
        Assert.Equal(
            "'Computed' on 'App.Loaders.ReportLoader' is an access rule the build cannot read, because the constructor of 'App.ComputedAttribute' does more than assign constants to Policy, Roles and AuthenticationSchemes, and a rule the build cannot read is never taken for no rule; set its policy and roles with constants, in its constructor or where it is applied, or use [Authorize] itself",
            unreadable[0].GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Contains("because 'App.OwnDataAttribute' implements IAuthorizeData itself", unreadable[1].GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains("because 'Rules.ExternalAttribute' is compiled into another assembly, so the build cannot see what its constructor sets (name Policy, Roles and AuthenticationSchemes where it is applied, null for those it does not use, and they are read)", unreadable[2].GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.StartsWith("the constructor of 'App.ComputedAttribute'", Assert.Single(registry["/reports"].Access).Unreadable, StringComparison.Ordinal);
        Assert.StartsWith("'Rules.ExternalAttribute' is compiled into another assembly", Assert.Single(registry["/external"].Access).Unreadable, StringComparison.Ordinal);
        Assert.Equal(new Aioros.Pages.PageAccess(null, "lib"), Assert.Single(registry["/named"].Access));
        Assert.Equal(("AIOROS058", "App.Computed"), (Assert.Single(functions.Diagnostics).Id, Text(functions.Diagnostics[0])));
    }

    [Fact]
    [Trait("AC", "ACCESS-13")]
    public void ALoadersLoadMethodCarriesRulesAndAnAccessAttributeAnywhereElseIsAnError()
    {
        const string Typed = """
            using Aioros.Pages;
            using Microsoft.AspNetCore.Authorization;
            namespace App.Loaders;
            {{class}}
            public sealed class {{name}}
            {
                {{method}} public LoaderResult<App.Models.Report> Load() => LoaderResult.With(new App.Models.Report("x"), "Report");
                {{helper}} public int Helper() => 1;
                {{property}} public int Count { get; set; }
            }
            """;
        static string Shape(string name, string type = "", string method = "", string helper = "", string property = "") =>
            Typed.Replace("{{name}}", name, StringComparison.Ordinal).Replace("{{class}}", type, StringComparison.Ordinal).Replace("{{method}}", method, StringComparison.Ordinal)
                .Replace("{{helper}}", helper, StringComparison.Ordinal).Replace("{{property}}", property, StringComparison.Ordinal);
        var result = new GeneratorHarness()
            .Source(Authorization)
            .Source("""
                using Microsoft.AspNetCore.Authorization;
                namespace App
                {
                    [System.AttributeUsage(System.AttributeTargets.All)] public sealed class GuardAttribute : AuthorizeAttribute { }
                }

                namespace App.Models
                {
                    public sealed record Shell(string User);
                    public sealed record Report(string Name);
                    public sealed class ShellModel(Shell shell) { public Shell Shell { get; } = shell; }
                    public sealed class ReportModel(Report report) { public Report Report { get; } = report; }
                    public sealed class ModeledModel
                    {
                        [Authorize] public void Save() { }
                        [App.Guard] public int Total { get; set; }
                    }
                }

                namespace App.Views
                {
                    public partial class Recent { }
                }
                """)
            .Source(Shape("MethodLoader", method: "[Authorize(Roles = \"m\")]"), "Pages/method/Page.Loader.cs")
            .Source(Shape("BothLoader", type: "[Authorize(Roles = \"c\")]", method: "[Authorize(Roles = \"m\")]"), "Pages/both/Page.Loader.cs")
            .Source(Shape("OpenLoader", method: "[AllowAnonymous]"), "Pages/(app)/open/Page.Loader.cs")
            .Source(Shape("StrayLoader", helper: "[Authorize]", property: "[App.Guard]"), "Pages/stray/Page.Loader.cs")
            .Source("""
                using Aioros.Pages;
                using Microsoft.AspNetCore.Authorization;
                namespace App.Loaders;
                public sealed class NestedLoader
                {
                    public LoaderResult<App.Models.Report> Load()
                    {
                        [Authorize] static string Name() => "x";
                        System.Func<string> named = [Authorize] () => Name();
                        return LoaderResult.With(new App.Models.Report(named()), "Report");
                    }
                }
                """, "Pages/nested/Page.Loader.cs")
            .Source(Shape("RecentLoader", method: "[Authorize(Roles = \"v\")]"), "Views/Recent.Loader.cs")
            .Source("""
                using System.Threading;
                using System.Threading.Tasks;
                using Aioros.Pages;
                using Microsoft.AspNetCore.Authorization;
                namespace App.Loaders;
                public sealed class ShellLoader : ILoader<App.Models.Shell>
                {
                    [Authorize(Roles = "l")]
                    public ValueTask<LoaderResult<App.Models.Shell>> LoadAsync(PageRequest request, CancellationToken cancellationToken) =>
                        ValueTask.FromResult<LoaderResult<App.Models.Shell>>(new App.Models.Shell("x"));
                }
                """, "Pages/(app)/Layout.Loader.cs")
            .Xaml("Pages/method/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/both/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/(app)/Layout.axaml", "<ContentControl />", "ShellModel")
            .Xaml("Pages/(app)/open/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/(app)/inner/Page.axaml", "<TextBlock />")
            .Xaml("Pages/stray/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/nested/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/modeled/Page.axaml", "<TextBlock />", "ModeledModel")
            .Xaml("Views/Recent.axaml", "<TextBlock />", "ReportModel", " x:Class=\"App.Views.Recent\"")
            .Xaml("Pages/home/Page.axaml", "<v:Recent />", extra: " xmlns:v=\"using:App.Views\"")
            .Run();
        var functions = new GeneratorHarness()
            .Source(Functions.ServerFunctionGeneratorTests.Inheritable)
            .Source("""
                using System.Threading.Tasks;
                using Microsoft.AspNetCore.Authorization;
                namespace Shop;
                [System.AttributeUsage(System.AttributeTargets.All)] public sealed class GuardAttribute : AuthorizeAttribute { }
                public interface IStore { Task BuyAsync(); [Guard] int Size { get; } }
                [Authorize]
                public sealed class Store : IStore
                {
                    public Task BuyAsync()
                    {
                        [Authorize] static Task Done() => Task.CompletedTask;
                        return Done();
                    }

                    public int Size => 1;
                    [Authorize] public void Audit() { }
                    [Guard] public int Count { get; set; }
                }
                public static class Setup
                {
                    public static void Compose(Aioros.Hosting.Builder builder) => Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IStore, Store>(builder);
                }
                """)
            .Run();
        var pages = result.Pages(out _).ToDictionary(page => page.Route);
        static string Owner(Microsoft.CodeAnalysis.Diagnostic diagnostic) => diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture).Split('\'')[3];

        Assert.Equal([new Aioros.Pages.PageAccess(null, "m")], pages["/method"].Access);
        Assert.Equal([new Aioros.Pages.PageAccess(null, "c"), new Aioros.Pages.PageAccess(null, "m")], pages["/both"].Access);
        Assert.Equal([new Aioros.Pages.PageAccess(null, "l")], pages["/inner"].Access);
        Assert.True(pages["/open"].AllowAnonymous);
        Assert.Equal([new Aioros.Pages.PageAccess(null, "v")], pages["/home"].Views[0].View.Access);
        var stray = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS059").ToList();
        Assert.Equal(["App.Loaders.NestedLoader.Load.Name", "App.Loaders.StrayLoader.Count", "App.Loaders.StrayLoader.Helper", "App.Models.ModeledModel.Save", "App.Models.ModeledModel.Total", "a lambda in App.Loaders.NestedLoader.Load"], stray.Select(Owner).Order(StringComparer.Ordinal));
        Assert.Equal(6, result.Diagnostics.Length);
        Assert.All(stray, diagnostic => Assert.Equal(Microsoft.CodeAnalysis.DiagnosticSeverity.Error, diagnostic.Severity));
        Assert.Equal(
            "'Authorize' on 'App.Loaders.StrayLoader.Helper' is never applied, so it protects nothing: access rules are read on a loader's class and its load method, a page model's class, and a server function's implementation, its interface and their methods; move it to one of those",
            stray.Single(diagnostic => Owner(diagnostic) == "App.Loaders.StrayLoader.Helper").GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(["Shop.IStore.Size", "Shop.Store.Audit", "Shop.Store.BuyAsync.Done", "Shop.Store.Count"], functions.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS059").Select(Owner).Order(StringComparer.Ordinal));
        Assert.Equal(4, functions.Diagnostics.Length);
    }

    [Fact]
    [Trait("AC", "ACCESS-14")]
    public void AuthenticationSchemesAreCarriedWithEachRule()
    {
        var result = new GeneratorHarness()
            .Source(Authorization)
            .Source("""
                namespace App
                {
                    public sealed class ApiOnlyAttribute : Microsoft.AspNetCore.Authorization.AuthorizeAttribute { public ApiOnlyAttribute() { AuthenticationSchemes = "Bearer"; Roles = "api"; } }
                }

                namespace App.Models
                {
                    public sealed record Report(string Name);
                    public sealed class ReportModel(Report report) { public Report Report { get; } = report; }
                }
                """)
            .Source(Loader("BearerLoader", "Report", "[Microsoft.AspNetCore.Authorization.Authorize(AuthenticationSchemes = \"Bearer\")]"), "Pages/bearer/Page.Loader.cs")
            .Source(Loader("ApiLoader", "Report", "[App.ApiOnly]"), "Pages/api/Page.Loader.cs")
            .Xaml("Pages/bearer/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/api/Page.axaml", "<TextBlock />", "ReportModel")
            .Run();
        var functions = new GeneratorHarness()
            .Source(Functions.ServerFunctionGeneratorTests.Inheritable)
            .Source("""
                using System.Threading.Tasks;
                namespace Shop;
                public interface IStore { Task BuyAsync(); }
                [Microsoft.AspNetCore.Authorization.Authorize(AuthenticationSchemes = "Bearer")] public sealed class Store : IStore { public Task BuyAsync() => Task.CompletedTask; }
                public static class Setup
                {
                    public static void Compose(Aioros.Hosting.Builder builder) => Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<IStore, Store>(builder);
                }
                """)
            .Run();
        var pages = result.Pages(out _).ToDictionary(page => page.Route);
        var route = ((Aioros.Runtime.Functions.ServerFunctionGroup)functions.Load().GetType("Shop.StoreFunctions")!.GetProperty("Group")!.GetValue(null)!).Routes.Single();

        Assert.Empty(result.Diagnostics);
        Assert.Equal([new Aioros.Pages.PageAccess(null, null) { AuthenticationSchemes = "Bearer" }], pages["/bearer"].Access);
        Assert.Equal([new Aioros.Pages.PageAccess(null, "api") { AuthenticationSchemes = "Bearer" }], pages["/api"].Access);
        Assert.Equal([new Aioros.Runtime.Functions.ServerFunctionAccess(null, null) { AuthenticationSchemes = "Bearer" }], route.Access);
    }

    private static string Loader(string name, string data, string attribute) => $$"""
        using System.Threading;
        using System.Threading.Tasks;
        using Aioros.Pages;
        namespace App.Loaders;
        {{attribute}}
        public sealed class {{name}} : ILoader<App.Models.{{data}}>
        {
            public ValueTask<LoaderResult<App.Models.{{data}}>> LoadAsync(PageRequest request, CancellationToken cancellationToken) =>
                ValueTask.FromResult<LoaderResult<App.Models.{{data}}>>(new App.Models.{{data}}("x"));
        }
        """;
}
