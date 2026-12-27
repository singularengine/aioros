using System.Collections.Immutable;
using System.Globalization;
using Aioros.Pages;

namespace Aioros.Generators.Tests.Pages;

public sealed class PageReceiveGeneratorTests
{
    private const string Data = """
        namespace App.Models;
        public sealed record IssueData(string Id);
        public sealed record ShellData(string User);
        """;

    private const string Recipient = """
        namespace CommunityToolkit.Mvvm.Messaging;
        public interface IRecipient<in TMessage> where TMessage : class { void Receive(TMessage message); }
        """;

    private static string Loader(string name, string data, string body) => $$"""
        using System.Threading;
        using System.Threading.Tasks;
        using Aioros.Pages;
        namespace App.Loaders;
        public sealed class {{name}} : ILoader<App.Models.{{data}}>
        {
            public ValueTask<LoaderResult<App.Models.{{data}}>> LoadAsync(PageRequest request, CancellationToken cancellationToken) =>
                ValueTask.FromResult<LoaderResult<App.Models.{{data}}>>(new App.Models.{{data}}({{body}}));
        }
        """;

    private static PageRequest Request(string id) =>
        new("/issues/" + id, ImmutableDictionary<string, string>.Empty.Add("id", id), ImmutableDictionary<string, string>.Empty);

    [Fact]
    [Trait("AC", "GENERATOR-23")]
    public async Task ViewModelsThatReceiveDataGetItPushedAsync()
    {
        var result = new GeneratorHarness()
            .Source(Data)
            .Source(Recipient)
            .Source("""
                namespace App.Models;
                public sealed class IssueModel(IssueData data) { public IssueData Data { get; private set; } = data; public void Receive(IssueData data) => Data = data; public void Receive(string other) { } }
                public sealed class ShellModel(ShellData data) : CommunityToolkit.Mvvm.Messaging.IRecipient<ShellData> { public ShellData Data { get; private set; } = data; void CommunityToolkit.Mvvm.Messaging.IRecipient<ShellData>.Receive(ShellData data) => Data = data; }
                public sealed class PlainModel(IssueData data) { public IssueData Data { get; } = data; }
                """)
            .Source(Loader("IssueLoader", "IssueData", "request.Value(\"id\")!"), "Pages/issues/[id]/Page.Loader.cs")
            .Source(Loader("ShellLoader", "ShellData", "request.Value(\"id\")!"), "Pages/Layout.Loader.cs")
            .Source(Loader("PlainLoader", "IssueData", "request.Value(\"id\")!"), "Pages/plain/[id]/Page.Loader.cs")
            .Xaml("Pages/Layout.axaml", "<a:Outlet />", "ShellModel")
            .Xaml("Pages/issues/[id]/Page.axaml", "<TextBlock />", "IssueModel")
            .Xaml("Pages/plain/[id]/Page.axaml", "<TextBlock />", "PlainModel")
            .Run();
        var pages = result.Pages(out _);
        var issue = pages.Single(page => page.Route == "/issues/{id}");
        var plain = pages.Single(page => page.Route == "/plain/{id}");

        var first = (await issue.Loader!.LoadAsync(new Services(), Request("7"), TestContext.Current.CancellationToken)).Data;
        var second = (await issue.Loader.LoadAsync(new Services(), Request("8"), TestContext.Current.CancellationToken)).Data;
        var model = issue.Loader.CreateModel(new Services(), first)!;
        issue.Loader.Receive!(model, second);
        var shellFirst = (await issue.Layouts[0].Loader!.LoadAsync(new Services(), Request("ada"), TestContext.Current.CancellationToken)).Data;
        var shellSecond = (await issue.Layouts[0].Loader!.LoadAsync(new Services(), Request("grace"), TestContext.Current.CancellationToken)).Data;
        var shell = issue.Layouts[0].Loader!.CreateModel(new Services(), shellFirst)!;
        issue.Layouts[0].Loader!.Receive!(shell, shellSecond);

        Assert.Empty(result.Diagnostics);
        Assert.Same(second, model.GetType().GetProperty("Data")!.GetValue(model));
        Assert.Same(shellSecond, shell.GetType().GetProperty("Data")!.GetValue(shell));
        Assert.Null(plain.Loader!.Receive);
    }

    [Fact]
    [Trait("AC", "GENERATOR-24")]
    public void AmbiguousOrWrongReceiveMethodsAreBuildErrors()
    {
        var diagnostics = new GeneratorHarness()
            .Source(Data)
            .Source(Recipient)
            .Source("""
                namespace App.Models;
                public sealed class Hidden(IssueData data) { private void Receive(IssueData data) { } }
                public sealed class Answering(IssueData data) { public bool Receive(IssueData data) => true; }
                public sealed class Wider(IssueData data) { public void Receive(IssueData data, int version) { } }
                public sealed class Twice(ShellData data) : CommunityToolkit.Mvvm.Messaging.IRecipient<ShellData> { public void Receive(ShellData data) { } void CommunityToolkit.Mvvm.Messaging.IRecipient<ShellData>.Receive(ShellData data) { } }
                """)
            .Source(Loader("HiddenLoader", "IssueData", "\"1\""), "Pages/hidden/Page.Loader.cs")
            .Source(Loader("AnsweringLoader", "IssueData", "\"1\""), "Pages/answering/Page.Loader.cs")
            .Source(Loader("WiderLoader", "IssueData", "\"1\""), "Pages/wider/Page.Loader.cs")
            .Source(Loader("TwiceLoader", "ShellData", "\"1\""), "Pages/twice/Page.Loader.cs")
            .Xaml("Pages/hidden/Page.axaml", "<TextBlock />", "Hidden")
            .Xaml("Pages/answering/Page.axaml", "<TextBlock />", "Answering")
            .Xaml("Pages/wider/Page.axaml", "<TextBlock />", "Wider")
            .Xaml("Pages/twice/Page.axaml", "<TextBlock />", "Twice")
            .Run()
            .Diagnostics;

        Assert.Equal(["AIOROS008", "AIOROS008", "AIOROS008", "AIOROS008"], diagnostics.Select(diagnostic => diagnostic.Id));
        Assert.Equal(
            ["/app/Pages/answering/Page.axaml", "/app/Pages/hidden/Page.axaml", "/app/Pages/twice/Page.axaml", "/app/Pages/wider/Page.axaml"],
            diagnostics.Select(diagnostic => diagnostic.Location.GetLineSpan().Path).Order(StringComparer.Ordinal));
        Assert.Contains(diagnostics, diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture).Contains("App.Models.Twice", StringComparison.Ordinal) && diagnostic.GetMessage(CultureInfo.InvariantCulture).Contains("two", StringComparison.Ordinal));
        Assert.All(diagnostics, diagnostic => Assert.Contains("Receive", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "GENERATOR-39")]
    public void ViewModelsWithCommandsThatTakeTheirLoadersDataNeedNoReceive()
    {
        var result = new GeneratorHarness()
            .Source(Data)
            .Source("""
                using System.Windows.Input;
                namespace App.Models;
                public sealed class IssueModel(IssueData data) { public IssueData Data { get; } = data; public string Note { get; set; } = ""; public ICommand? Save { get; } }
                public sealed class ShellModel(ShellData data) { public ShellData Data { get; } = data; public string Filter { get; set; } = ""; public ICommand? Refresh { get; } }
                public sealed class KeptModel(IssueData data) { public IssueData Data { get; private set; } = data; public string Note { get; set; } = ""; public ICommand? Save { get; } public void Receive(IssueData data) => Data = data; }
                public sealed class ReadModel(IssueData data) { public IssueData Data { get; } = data; public string Note { get; set; } = ""; }
                public sealed class LeavingModel(IssueData data) { public IssueData Data { get; } = data; public ICommand? Leave { get; } }
                public sealed class FormModel { public string Note { get; set; } = ""; public ICommand? Save { get; } }
                """, "Models/Models.cs")
            .Source(Loader("ShellLoader", "ShellData", "\"ada\""), "Pages/Layout.Loader.cs")
            .Source(Loader("IssueLoader", "IssueData", "\"7\""), "Pages/issues/Page.Loader.cs")
            .Source(Loader("KeptLoader", "IssueData", "\"7\""), "Pages/kept/Page.Loader.cs")
            .Source(Loader("ReadLoader", "IssueData", "\"7\""), "Pages/read/Page.Loader.cs")
            .Source(Loader("LeavingLoader", "IssueData", "\"7\""), "Pages/leaving/Page.Loader.cs")
            .Xaml("Pages/Layout.axaml", "<a:Outlet />", "ShellModel")
            .Xaml("Pages/issues/Page.axaml", "<TextBlock />", "IssueModel")
            .Xaml("Pages/kept/Page.axaml", "<TextBlock />", "KeptModel")
            .Xaml("Pages/read/Page.axaml", "<TextBlock />", "ReadModel")
            .Xaml("Pages/leaving/Page.axaml", "<TextBlock />", "LeavingModel")
            .Xaml("Pages/form/Page.axaml", "<TextBlock />", "FormModel")
            .Run();
        var pages = result.Pages(out var assembly);

        Assert.Empty(result.Diagnostics);
        var snapshot = pages.Single(static page => page.Route == "/issues").Snapshot!;
        var shell = Activator.CreateInstance(assembly.GetType("App.Models.ShellModel")!, Activator.CreateInstance(assembly.GetType("App.Models.ShellData")!, "ada"))!;
        var issue = Activator.CreateInstance(assembly.GetType("App.Models.IssueModel")!, Activator.CreateInstance(assembly.GetType("App.Models.IssueData")!, "7"))!;
        Assert.Contains("Filter", snapshot.Types[snapshot.Roots[0]!(shell)].Fields);
        Assert.Contains("Note", snapshot.Types[snapshot.Roots[1]!(issue)].Fields);
    }
}
