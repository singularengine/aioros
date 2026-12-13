namespace Aioros.Generators.Tests.Pages;

public sealed class LibraryWithoutAvaloniaGeneratorTests
{
    private const string Core = """
        using System;
        using CommunityToolkit.Mvvm.Messaging;
        using ReactiveUI;

        namespace App.Models
        {
            public sealed record Saved(int Page);

            public interface IDialogs
            {
                bool Confirm();
            }

            public sealed class Pager
            {
                public int Next(int page) => page + 1;
            }

            public sealed class CatalogModel(IDialogs dialogs)
            {
                private readonly Pager _pager = new();

                public Action? ShowDialog { get; set; }

                public Interaction<string, bool> Ask { get; } = new();

                public int Page { get; set; }

                public void Show() => ShowDialog?.Invoke();

                public void Send() => WeakReferenceMessenger.Default.Send(new Saved(Page), 0);

                public void Handle() => Ask.Handle("Sure?");

                public void Confirm() => Page = dialogs.Confirm() ? 1 : 0;

                public void Next() => Page++;

                public void Turn() => Page = _pager.Next(Page);
            }
        }
        """;

    private const string Dialogs = """
        namespace App.Views
        {
            public sealed class Dialogs : App.Models.IDialogs
            {
                public bool Confirm() => new Avalonia.Controls.Window() is not null;
            }
        }
        """;

    private const string Plain = """
        using System;

        namespace App.Models
        {
            public sealed class PlainModel
            {
                public Action? ShowDialog { get; set; }

                public int Page { get; set; }

                public void Show() => ShowDialog?.Invoke();

                public void Next() => Page++;
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-433")]
    public void CommandsOfAReferencedProjectWithoutAvaloniaAreJudgedByTheirCode()
    {
        var page = Assert.Single(Harness("Shop.Core", Core)
            .ReferencedSource("Models.cs", Core, "Shop.Core")
            .Source(Dialogs)
            .Xaml("Pages/catalog/Page.axaml", Buttons(["Show", "Send", "Handle", "Confirm", "Next", "Turn"]), "CatalogModel")
            .Run().Pages(out _));

        Assert.Equal(["Next()", "Turn()"], page.AnywhereCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-434")]
    public void AReferencedAssemblyWithoutAvaloniaWhoseCodeCannotBeReadIsRefusedOrJudgedAsAWhole()
    {
        var unbound = Assert.Single(Harness("Shop.Plain", Plain)
            .ReferencedSource("Models.cs", Plain, "Shop.Plain")
            .ReferencedSource("Missing.cs", "namespace App.Models { public static class Lost { public static Missing.Kind? Kind { get; set; } } }", "Shop.Plain")
            .Xaml("Pages/plain/Page.axaml", Buttons(["Show", "Next"]), "PlainModel")
            .Run().Pages(out _));
        var compiled = Assert.Single(Harness("Shop.Plain", Plain)
            .Xaml("Pages/plain/Page.axaml", Buttons(["Show", "Next"]), "PlainModel")
            .Run().Pages(out _));

        Assert.Empty(unbound.AnywhereCommands);
        Assert.Equal(["Next()", "Show()"], compiled.AnywhereCommands);
    }

    private static GeneratorHarness Harness(string name, string code) =>
        new GeneratorHarness()
            .Library("Avalonia.Base", ToolkitStubs.Avalonia, Libraries.Framework)
            .Library("CommunityToolkit.Mvvm", ToolkitStubs.Toolkit, Libraries.Framework)
            .Library("ReactiveUI", ToolkitStubs.ReactiveUI, Libraries.Framework)
            .Library(name, [code], Libraries.FrameworkAndLibraries);

    private static string Buttons(string[] commands) =>
        "<StackPanel>" + string.Concat(commands.Select(command => $$"""<Button Command="{Binding {{command}}}" />""")) + "</StackPanel>";
}
