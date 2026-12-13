using System.Collections.Immutable;
using System.Text.Json;
using System.Windows.Input;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.Pages;

public sealed class ViewContractGeneratorTests
{
    private const string Contract = """
        using System.Collections.Generic;
        using System.Windows.Input;
        using Aioros.Pages;
        namespace App.Models;
        [ViewContract]
        public interface IInboxModel
        {
            string Workspace { get; }
            int Unread { get; }
            IReadOnlyList<MessageRow> Messages { get; }
            ICommand Archive { get; }
        }
        public sealed record MessageRow(string Id, string Subject);
        public sealed class Clock { public string Now => "now"; }
        """;

    private const string Implementation = """
        using System.Collections.Generic;
        using System.Windows.Input;
        namespace App.Models;
        public sealed class InboxModel : IInboxModel
        {
            public string Workspace => "Real";
            public int Unread => 7;
            public IReadOnlyList<MessageRow> Messages { get; } = [new MessageRow("r", "Real")];
            public ICommand Archive => null!;
            public string Extra => "extra";
        }
        """;

    private const string Fake = """
        using System.Collections.Generic;
        using System.Windows.Input;
        using Aioros.Pages;
        namespace App.Models;
        [DesignData]
        public sealed class InboxFake(Clock clock) : IInboxModel
        {
            public string Workspace => "Fake " + clock.Now;
            public int Unread => 1;
            public IReadOnlyList<MessageRow> Messages { get; } = [];
            public ICommand Archive => null!;
        }
        """;

    private const string FakePath = "Models/InboxFake.Design.cs";

    private const string Bound = """<StackPanel><TextBlock Text="{Binding Workspace}" /><TextBlock Text="{Binding Unread}" /></StackPanel>""";

    [Fact]
    [Trait("AC", "CONTRACT-01")]
    public void AContractPagesModelIsItsOneHandWrittenImplementation()
    {
        var result = new GeneratorHarness()
            .Source(Contract).Source(Implementation).Source(Fake, FakePath)
            .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
            .Run();
        var page = Assert.Single(result.Pages(out _));

        var model = page.CreateModel(new Services());

        Assert.Empty(result.Diagnostics);
        Assert.Equal("App.Models.InboxModel", model?.GetType().FullName);
    }

    [Fact]
    [Trait("AC", "CONTRACT-02")]
    public async Task AContractPageWithALoaderBuildsItsImplementationFromTheLoadersDataAsync()
    {
        var result = new GeneratorHarness()
            .Source(Contract)
            .Source("""
                using System.Collections.Generic;
                using System.Windows.Input;
                namespace App.Models;
                public sealed record InboxData(string Workspace);
                public sealed class InboxModel(InboxData data) : IInboxModel
                {
                    public string Workspace => data.Workspace;
                    public int Unread => 0;
                    public IReadOnlyList<MessageRow> Messages { get; } = [];
                    public ICommand Archive => null!;
                }
                """)
            .Source("""
                using System.Threading;
                using System.Threading.Tasks;
                using Aioros.Pages;
                namespace App.Loaders;
                public sealed class InboxLoader : ILoader<App.Models.InboxData>
                {
                    public ValueTask<LoaderResult<App.Models.InboxData>> LoadAsync(PageRequest request, CancellationToken cancellationToken) =>
                        ValueTask.FromResult<LoaderResult<App.Models.InboxData>>(new App.Models.InboxData("Loaded"));
                }
                """, "Pages/Page.Loader.cs")
            .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
            .Run();
        var page = Assert.Single(result.Pages(out var assembly));

        var data = (await page.Loader!.LoadAsync(new Services(), PageRequest.For("/"), TestContext.Current.CancellationToken)).Data;
        var model = page.Loader.CreateModel(new Services(), data);

        Assert.Empty(result.Diagnostics);
        Assert.Equal("App.Models.InboxModel", model?.GetType().FullName);
        Assert.Equal("Loaded", assembly.GetType("App.Models.IInboxModel")!.GetProperty("Workspace")!.GetValue(model));
    }

    [Fact]
    [Trait("AC", "CONTRACT-03")]
    public void AContractWithNoHandWrittenImplementationIsAWarning()
    {
        var result = new GeneratorHarness()
            .Source(Contract).Source(Fake, FakePath)
            .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
            .Run();
        var page = Assert.Single(result.Pages(out _));

        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal(("AIOROS035", DiagnosticSeverity.Warning), (warning.Id, warning.Severity));
        Assert.Contains("Pages/Page.axaml", warning.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains("App.Models.IInboxModel", warning.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Null(page.CreateModel(new Services(new object())));
    }

    [Fact]
    [Trait("AC", "CONTRACT-04")]
    public void AContractWithSeveralHandWrittenImplementationsIsAWarningNamingThem()
    {
        var result = new GeneratorHarness()
            .Source(Contract).Source(Implementation)
            .Source(Implementation.Replace("class InboxModel", "class OtherInboxModel", StringComparison.Ordinal))
            .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
            .Run();
        var page = Assert.Single(result.Pages(out _));

        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal(("AIOROS036", DiagnosticSeverity.Warning), (warning.Id, warning.Severity));
        Assert.Contains("App.Models.InboxModel", warning.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains("App.Models.OtherInboxModel", warning.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Null(page.CreateModel(new Services()));
    }

    [Fact]
    [Trait("AC", "CONTRACT-05")]
    public void AccessorsOfAContractPageReadTheMembersItsContractDeclares()
    {
        var result = new GeneratorHarness()
            .Source(Host).Source(Contract).Source(Implementation)
            .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
            .Run();
        var assembly = result.Load();
        var all = (ImmutableArray<MemberAccessor>)assembly.GetType("Aioros.Generated.AiorosAccessors")!.GetProperty("All")!.GetValue(null)!;
        var model = Activator.CreateInstance(assembly.GetType("App.Models.InboxModel")!)!;
        var accessors = all.Where(accessor => accessor.Owner.Name == "InboxModel").ToDictionary(accessor => accessor.Name);

        Assert.Empty(result.Diagnostics);
        Assert.Superset(new HashSet<string>(["Workspace", "Unread", "Messages", "Archive"]), accessors.Keys.ToHashSet());
        Assert.Equal(("Real", 7), (accessors["Workspace"].Get(model), accessors["Unread"].Get(model)));
    }

    [Fact]
    [Trait("AC", "CONTRACT-06")]
    public void ADesignBuildWritesAMockOfTheContractFilledFromScenarioData()
    {
        var result = new GeneratorHarness()
            .Property("AiorosDesign", "true")
            .Source(Contract).Source(Implementation)
            .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
            .File("Pages/Page.scenarios.json", """{ "scenarios": { "default": { "page": { "workspace": "Acme" } } } }""")
            .Run();
        var page = Assert.Single(result.Pages(out var assembly));
        var contract = assembly.GetType("App.Models.IInboxModel")!;
        using var full = JsonDocument.Parse("""{ "workspace": "Acme", "unread": 2, "messages": [{ "id": "1", "subject": "Hi" }] }""");
        using var partial = JsonDocument.Parse("""{ "workspace": "Acme" }""");

        var mock = page.Design!.Mock(full.RootElement)!;
        var sparse = page.Design.Mock(partial.RootElement)!;
        var archive = (ICommand)contract.GetProperty("Archive")!.GetValue(mock)!;

        Assert.Empty(result.Diagnostics);
        Assert.True(contract.IsInstanceOfType(mock));
        Assert.Equal("Aioros.Generated.Design.InboxModelMock", mock.GetType().FullName);
        Assert.True(mock.GetType().IsDefined(typeof(GeneratedMockAttribute), inherit: false));
        Assert.Equal(("Acme", 2), (contract.GetProperty("Workspace")!.GetValue(mock), contract.GetProperty("Unread")!.GetValue(mock)));
        var message = Assert.Single((System.Collections.IEnumerable)contract.GetProperty("Messages")!.GetValue(mock)!);
        Assert.Equal("Hi", message!.GetType().GetProperty("Subject")!.GetValue(message));
        Assert.Equal(0, contract.GetProperty("Unread")!.GetValue(sparse));
        Assert.True(archive.CanExecute(null));
        archive.Execute(null);
        var design = string.Join("\n", result.Sources.Where(source => source.Contains("namespace Aioros.Generated.Design", StringComparison.Ordinal)));
        Assert.NotEmpty(design);
        Assert.DoesNotContain("JsonSerializer", design, StringComparison.Ordinal);
        Assert.DoesNotContain("System.Reflection", design, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "CONTRACT-07")]
    public void ADesignBuildListsTheContractsFakesBuiltFromTheServices()
    {
        var result = new GeneratorHarness()
            .Property("AiorosDesign", "true")
            .Source(Contract).Source(Implementation).Source(Fake, FakePath)
            .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
            .File("Pages/Page.scenarios.json", """{ "scenarios": { "default": { "page": {} } } }""")
            .Run();
        var page = Assert.Single(result.Pages(out var assembly));
        var clock = Activator.CreateInstance(assembly.GetType("App.Models.Clock")!)!;

        var fake = page.Design!.Fakes["InboxFake"](new Services(clock));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(["InboxFake"], page.Design.Fakes.Keys);
        Assert.Equal("Fake now", assembly.GetType("App.Models.IInboxModel")!.GetProperty("Workspace")!.GetValue(fake));
    }

    [Fact]
    [Trait("AC", "CONTRACT-20")]
    public void ADesignBuildWritesAMockOfEveryContractBoundByAPageOrNot()
    {
        const string Draft = """
            using Aioros.Pages;
            namespace App.Models;
            [ViewContract]
            public interface IDraftModel
            {
                string Title { get; }
            }
            """;
        var design = new GeneratorHarness()
            .Property("AiorosDesign", "true")
            .Source(Contract).Source(Implementation).Source(Draft)
            .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
            .Run();
        var release = new GeneratorHarness()
            .Source(Contract).Source(Implementation).Source(Draft)
            .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
            .Run();
        var contracts = Contracts(design);
        using var data = JsonDocument.Parse("""{ "title": "Drafted" }""");

        var mock = contracts["App.Models.IDraftModel"].Mock(data.RootElement)!;

        Assert.Empty(design.Diagnostics);
        Assert.Equal(["App.Models.IDraftModel", "App.Models.IInboxModel"], contracts.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Drafted", mock.GetType().GetProperty("Title")!.GetValue(mock));
        Assert.Empty(Contracts(release));
    }

    private static ImmutableDictionary<string, PageDesign> Contracts(GeneratorResult result)
    {
        result.Pages(out var assembly);
        return (ImmutableDictionary<string, PageDesign>)assembly.GetType("Aioros.Generated.AiorosPages")!.GetProperty("Contracts")!.GetValue(null)!;
    }

    [Fact]
    [Trait("AC", "CONTRACT-08")]
    public void AReleaseBuildHasNoMockAndNoFake()
    {
        foreach (var harness in new[] { new GeneratorHarness(), new GeneratorHarness().Property("AiorosDesign", "false") })
        {
            var result = harness
                .Source(Contract).Source(Implementation).Source(Fake, FakePath)
                .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
                .File("Pages/Page.scenarios.json", """{ "scenarios": { "default": { "page": {} } } }""")
                .Run();
            var page = Assert.Single(result.Pages(out var assembly));

            Assert.Empty(result.Diagnostics);
            Assert.Null(page.Design);
            Assert.DoesNotContain(assembly.GetTypes(), type => type.Namespace == "Aioros.Generated.Design");
            Assert.DoesNotContain(result.Sources.Where(source => !source.Contains("class InboxFake(", StringComparison.Ordinal)), source => source.Contains("InboxFake", StringComparison.Ordinal));
        }
    }

    [Fact]
    [Trait("AC", "CONTRACT-09")]
    public void AnInvalidDefaultScenarioIsReportedWithItsPosition()
    {
        var result = new GeneratorHarness()
            .Property("AiorosDesign", "true")
            .Source(Contract).Source(Implementation)
            .Xaml("Pages/broken/Page.axaml", Bound, "IInboxModel")
            .File("Pages/broken/Page.scenarios.json", "{\n  \"scenarios\": {\n    \"default\": { \"page\": { \"unread\": } }\n  }\n}")
            .Xaml("Pages/unknown/Page.axaml", Bound, "IInboxModel")
            .File("Pages/unknown/Page.scenarios.json", "{\n  \"scenarios\": {\n    \"default\": {\n      \"page\": { \"workspace\": \"Acme\", \"owner\": \"ann\" }\n    }\n  }\n}")
            .Xaml("Pages/kinds/Page.axaml", Bound, "IInboxModel")
            .File("Pages/kinds/Page.scenarios.json", "{\n  \"scenarios\": {\n    \"default\": {\n      \"page\": {\n        \"unread\": \"two\",\n        \"messages\": { \"id\": \"1\" }\n      }\n    }\n  }\n}")
            .Run();

        var found = result.Diagnostics
            .Select(diagnostic => (diagnostic.Id, diagnostic.Severity, File: Path.GetFileName(Path.GetDirectoryName(diagnostic.Location.GetLineSpan().Path)), Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, Column: diagnostic.Location.GetLineSpan().StartLinePosition.Character + 1, Message: diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)))
            .OrderBy(found => found.File, StringComparer.Ordinal).ThenBy(found => found.Line)
            .ToList();

        Assert.Equal(
            [("broken", 3, 38), ("kinds", 5, 19), ("kinds", 6, 21), ("unknown", 4, 38)],
            found.Select(found => (found.File!, found.Line, found.Column)));
        Assert.All(found, found => Assert.Equal(("AIOROS037", DiagnosticSeverity.Warning), (found.Id, found.Severity)));
        Assert.Contains("owner", found[3].Message, StringComparison.Ordinal);
        Assert.Contains("unread", found[1].Message, StringComparison.Ordinal);
        Assert.Contains("number", found[1].Message, StringComparison.Ordinal);
        Assert.Contains("messages", found[2].Message, StringComparison.Ordinal);
        Assert.Contains("list", found[2].Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "CONTRACT-10")]
    public void AContractPageWithNothingToRenderOnIsReported()
    {
        var result = new GeneratorHarness()
            .Property("AiorosDesign", "true")
            .Source(Contract)
            .Xaml("Pages/missing/Page.axaml", Bound, "IInboxModel")
            .Xaml("Pages/other/Page.axaml", Bound, "IInboxModel")
            .File("Pages/other/Page.scenarios.json", """{ "scenarios": { "empty": { "page": {} } } }""")
            .Run();

        var reported = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS038").Select(diagnostic => diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)).Order(StringComparer.Ordinal).ToList();

        Assert.Equal(2, reported.Count);
        Assert.Contains("Pages/missing/Page.axaml", reported[0], StringComparison.Ordinal);
        Assert.Contains("Pages/other/Page.axaml", reported[1], StringComparison.Ordinal);
        Assert.All(result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS038"), diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
    }

    [Fact]
    [Trait("AC", "CONTRACT-17")]
    public void InADesignBuildAContractPageWithNoImplementationRunsOnItsDefaultScenario()
    {
        static GeneratorHarness App() => new GeneratorHarness()
            .Source(Contract)
            .Source("""
                using System.Threading;
                using System.Threading.Tasks;
                using Aioros.Pages;
                namespace App.Loaders;
                public sealed class InboxLoader : ILoader<string>
                {
                    public static int Runs;
                    public ValueTask<LoaderResult<string>> LoadAsync(PageRequest request, CancellationToken cancellationToken)
                    {
                        Runs++;
                        return ValueTask.FromResult<LoaderResult<string>>("loaded");
                    }
                }
                """, "Pages/Page.Loader.cs")
            .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
            .File("Pages/Page.scenarios.json", """{ "scenarios": { "default": { "page": { "workspace": "Acme", "unread": 3 } } } }""");
        var designed = Assert.Single(App().Property("AiorosDesign", "true").Run().Pages(out var assembly));
        var release = Assert.Single(App().Run().Pages(out _));

        var model = designed.CreateModel(new Services());

        Assert.NotNull(model);
        var contract = assembly.GetType("App.Models.IInboxModel")!;
        Assert.True(contract.IsInstanceOfType(model));
        Assert.Equal(("Acme", 3), (contract.GetProperty("Workspace")!.GetValue(model), contract.GetProperty("Unread")!.GetValue(model)));
        Assert.Null(designed.Loader);
        Assert.Equal(0, (int)assembly.GetType("App.Loaders.InboxLoader")!.GetField("Runs")!.GetValue(null)!);
        Assert.Null(release.CreateModel(new Services()));
        Assert.NotNull(release.Loader);
    }

    [Fact]
    [Trait("AC", "CONTRACT-19")]
    public void AFakeOutsideADesignFileIsRefused()
    {
        foreach (var design in new[] { "true", "false" })
        {
            var outside = new GeneratorHarness().Property("AiorosDesign", design)
                .Source(Contract).Source(Implementation).Source(Fake, "Models/InboxFake.cs")
                .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
                .File("Pages/Page.scenarios.json", """{ "scenarios": { "default": { "page": {} } } }""")
                .Run();
            var inside = new GeneratorHarness().Property("AiorosDesign", design)
                .Source(Contract).Source(Implementation).Source(Fake, FakePath)
                .Xaml("Pages/Page.axaml", Bound, "IInboxModel")
                .File("Pages/Page.scenarios.json", """{ "scenarios": { "default": { "page": {} } } }""")
                .Run();

            var refused = Assert.Single(outside.Diagnostics);
            Assert.Equal(("AIOROS039", DiagnosticSeverity.Error), (refused.Id, refused.Severity));
            Assert.Equal("/app/Models/InboxFake.cs", refused.Location.GetLineSpan().Path);
            Assert.Contains("App.Models.InboxFake", refused.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
            Assert.Contains(".Design.cs", refused.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
            Assert.Empty(inside.Diagnostics);
        }
    }

    private const string Host = """
        namespace Aioros.Hosting
        {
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
                public static AiorosApp CreateBuilder(string[] args, AiorosApp app) => app;
            }
        }
        """;
}
