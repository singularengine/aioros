using System.Globalization;
using Aioros.Pages;

namespace Aioros.Generators.Tests.Pages;

public sealed class PageHeadGeneratorTests
{
    [Fact]
    [Trait("AC", "GENERATOR-37")]
    public void StaticTitlesAndMetadataAreReadFromTheXaml()
    {
        var result = new GeneratorHarness()
            .Source("namespace App.Models; public sealed class ShellModel { }")
            .Xaml("Pages/Layout.axaml", "<a:Outlet />", "ShellModel", " a:Page.Title=\"Lumen\" a:Page.TitleTemplate=\"%s · Lumen\" a:Page.Description=\"Every issue.\" a:Page.Indexable=\"False\"")
            .Xaml("Pages/about/Page.axaml", "<TextBlock />", extra: " a:Page.Title=\"About\" a:Page.Canonical=\"/about\" a:Page.Image=\"/og/about.png\" a:Page.Type=\"article\"")
            .Xaml("Pages/home/Page.axaml", "<TextBlock />", extra: " a:Page.AbsoluteTitle=\"Lumen, the tracker\"")
            .Xaml("Pages/plain/Page.axaml", "<TextBlock />")
            .Run();
        var pages = result.Pages(out _);
        var about = pages.Single(page => page.Route == "/about");

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new PageHead("Lumen", "%s · Lumen", false, new PageMetadata("Every issue.", Indexable: false)), about.Layouts[0].Head);
        Assert.Equal(new PageHead("About", Metadata: new PageMetadata(null, "/about", "/og/about.png", "article")), about.Head);
        Assert.Equal(new PageHead("Lumen, the tracker", AbsoluteTitle: true), pages.Single(page => page.Route == "/home").Head);
        Assert.Null(pages.Single(page => page.Route == "/plain").Head);
    }

    [Fact]
    [Trait("AC", "GENERATOR-401")]
    public void StaticMembersInTheHeadAreReadPerRequest()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Resources;
                public static class Strings
                {
                    public static string Summary => System.Globalization.CultureInfo.CurrentUICulture.Name == "es" ? "Resumen" : "Summary";
                    public static string About => System.Globalization.CultureInfo.CurrentUICulture.Name == "es" ? "Cada gasto." : "Every expense.";
                }
                """)
            .Xaml("Pages/home/Page.axaml", "<TextBlock />", extra: " xmlns:r=\"using:App.Resources\" a:Page.Title=\"{x:Static r:Strings.Summary}\" a:Page.Description=\"{x:Static r:Strings.About}\"")
            .Xaml("Pages/about/Page.axaml", "<TextBlock />", extra: " a:Page.Title=\"About\"")
            .Run();
        var pages = result.Pages(out _);
        var home = pages.Single(page => page.Route == "/home");
        var about = pages.Single(page => page.Route == "/about");
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("en");
            var english = home.Head;
            CultureInfo.CurrentUICulture = new CultureInfo("es");
            var spanish = home.Head;

            Assert.Empty(result.Diagnostics);
            Assert.Equal(new PageHead("Summary", Metadata: new PageMetadata("Every expense.")), english);
            Assert.Equal(new PageHead("Resumen", Metadata: new PageMetadata("Cada gasto.")), spanish);
            Assert.Equal(new PageHead("About"), about.Head);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    [Trait("AC", "GENERATOR-402")]
    public void OtherMarkupExtensionsInTheHeadAreReported()
    {
        var result = new GeneratorHarness()
            .Xaml("Pages/home/Page.axaml", "<TextBlock />", extra: " a:Page.Title=\"{Binding Title}\" a:Page.Description=\"Plain.\"")
            .Xaml("Pages/about/Page.axaml", "<TextBlock />", extra: " a:Page.Title=\"{x:Static q:Strings.About}\"")
            .Run();
        var pages = result.Pages(out _);
        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS034").Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)).ToList();

        Assert.Equal(2, warnings.Count);
        Assert.Contains(warnings, warning => warning.Contains("Pages/home/Page.axaml", StringComparison.Ordinal) && warning.Contains("a:Page.Title", StringComparison.Ordinal) && warning.Contains("{x:Static}", StringComparison.Ordinal) && warning.Contains("LoaderResult.With", StringComparison.Ordinal));
        Assert.Contains(warnings, warning => warning.Contains("Pages/about/Page.axaml", StringComparison.Ordinal));
        Assert.Equal(new PageHead(Metadata: new PageMetadata("Plain.")), pages.Single(page => page.Route == "/home").Head);
        Assert.Null(pages.Single(page => page.Route == "/about").Head);
    }
}
