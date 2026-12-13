namespace Aioros.Generators.Tests.Pages;

public sealed class PageAccessGeneratorTests
{
    private const string Authorization = """
        namespace Microsoft.AspNetCore.Authorization
        {
            public interface IAuthorizeData { string? Policy { get; set; } string? Roles { get; set; } }
            public interface IAllowAnonymous { }

            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
            public class AuthorizeAttribute : System.Attribute, IAuthorizeData
            {
                public AuthorizeAttribute() { }
                public AuthorizeAttribute(string policy) => Policy = policy;
                public string? Policy { get; set; }
                public string? Roles { get; set; }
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
                public sealed class OwnDataAttribute : System.Attribute, IAuthorizeData { public string? Policy { get; set; } public string? Roles { get; set; } }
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
            .Source(Loader("RecentLoader", "Report", string.Empty), "Views/Recent.Loader.cs")
            .Xaml("Pages/reports/Page.axaml", "<TextBlock />", "ReportModel")
            .Xaml("Pages/external/Page.axaml", "<TextBlock />", "ReportModel")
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
        var unreadable = pages.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS058").OrderBy(diagnostic => Text(diagnostic), StringComparer.Ordinal).ToList();

        Assert.Equal(["App.Computed", "App.OwnData", "Rules.External"], unreadable.Select(Text));
        Assert.All(unreadable.Concat(functions.Diagnostics), diagnostic => Assert.Equal(Microsoft.CodeAnalysis.DiagnosticSeverity.Error, diagnostic.Severity));
        Assert.Equal(
            "'Computed' on 'App.Loaders.ReportLoader' is an access rule the build cannot read, because the constructor of 'App.ComputedAttribute' does more than assign constants to Policy and Roles, and a rule the build cannot read is never taken for no rule; set its policy and roles with constants, in its constructor or where it is applied, or use [Authorize] itself",
            unreadable[0].GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Contains("because 'App.OwnDataAttribute' implements IAuthorizeData itself", unreadable[1].GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains("because 'Rules.ExternalAttribute' is compiled into another assembly", unreadable[2].GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Equal(("AIOROS058", "App.Computed"), (Assert.Single(functions.Diagnostics).Id, Text(functions.Diagnostics[0])));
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
