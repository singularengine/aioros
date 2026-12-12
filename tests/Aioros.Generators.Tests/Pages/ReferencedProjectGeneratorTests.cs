namespace Aioros.Generators.Tests.Pages;

public sealed class ReferencedProjectGeneratorTests
{
    private static readonly string[] Models = ["Form", "Recipient", "Validated", "Watched", "Plain"];

    private const string Symbols = """
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Input;

        namespace App.Models
        {
            public sealed partial class SymbolModel : ObservableObject
            {
                [RelayCommand]
                private void Native()
                {
                    #if NATIVE
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => { });
                    #endif
                }

                [RelayCommand]
                private void Web()
                {
                    #if WEB
                    _ = new Avalonia.Media.SolidColorBrush(default);
                    #endif
                }
            }
        }
        """;

    private const string Shadowed = """
        using Avalonia.Controls;
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Input;

        namespace App.Models
        {
            public sealed partial class ShadowModel : ObservableObject
            {
                public object? Anchor { get; private set; }

                [RelayCommand]
                private void Shadow() => Anchor = new Window();
            }
        }
        """;

    private const string Chained = """
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Input;

        namespace App.Models
        {
            public sealed partial class ChainModel : ObservableObject
            {
                [ObservableProperty]
                private string _caption = "";

                public ChainModel? Other { get; set; }

                partial void OnCaptionChanged(string value) => _ = new Avalonia.Media.SolidColorBrush(default);

                [RelayCommand]
                private void Tint() => _ = new Avalonia.Media.SolidColorBrush(default);

                [RelayCommand]
                private void Save() => Other = null;

                [RelayCommand]
                private void Chain() => TintCommand.Execute(null);

                [RelayCommand]
                private void Relay() => SaveCommand.Execute(null);

                [RelayCommand]
                private void Recaption() => this.Caption = "recaptioned";

                [RelayCommand]
                private void Forward() => Other!.Caption = "forwarded";

                [RelayCommand]
                private void Foreign() => Refresh();

                [RelayCommand(CanExecute = nameof(CanPaint))]
                private void Paint() => Other = null;

                private bool CanPaint() => new Avalonia.Media.SolidColorBrush(default) is not null;
            }
        }
        """;

    private const string ChainedGenerated = """
        namespace App.Models
        {
            public sealed partial class ChainModel
            {
                public string Caption { get => _caption; set { _caption = value; OnCaptionChanged(value); } }
                partial void OnCaptionChanged(string value);
                private void Refresh() { }
                public System.Windows.Input.ICommand TintCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Tint);
                public System.Windows.Input.ICommand SaveCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Save);
            }
        }
        """;

    private const string Platform = """
        [assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Shop.Modules")]

        namespace Shop.Platform
        {
            internal static class Hidden
            {
                public static void Post() => Avalonia.Threading.Dispatcher.UIThread.Post(() => { });
            }

            public static class Visible
            {
                public static void Post() => Avalonia.Threading.Dispatcher.UIThread.Post(() => { });
            }
        }
        """;

    private const string Access = """
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Input;

        namespace App.Models
        {
            public sealed partial class AccessModel : ObservableObject
            {
                public int Count { get; private set; }

                [RelayCommand]
                private void Internal() => Shop.Platform.Hidden.Post();

                [RelayCommand]
                private void Plain() => Count++;
            }
        }
        """;

    private const string Aliased = """
        extern alias Ui;

        namespace App.Models
        {
            public sealed partial class AccessModel
            {
                [CommunityToolkit.Mvvm.Input.RelayCommand]
                private void Aliased() => Ui::Shop.Platform.Visible.Post();
            }
        }
        """;

    private const string Notified = """
        using System.Collections.ObjectModel;
        using System.ComponentModel;
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Input;

        namespace App.Models
        {
            public abstract class BaseModel : ObservableObject
            {
                protected override void OnPropertyChanged(PropertyChangedEventArgs e) => Avalonia.Threading.Dispatcher.UIThread.Post(() => base.OnPropertyChanged(e));
            }

            public sealed partial class FormModel : BaseModel
            {
                [ObservableProperty]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;

                [RelayCommand]
                private void Raise() => OnPropertyChanged(nameof(Page));
            }

            public sealed partial class RecipientModel : ObservableObject
            {
                [ObservableProperty]
                [NotifyPropertyChangedRecipients]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            public sealed partial class ValidatedModel : ObservableObject
            {
                [ObservableProperty]
                [NotifyDataErrorInfo]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            public sealed partial class WatchedModel : ObservableObject
            {
                public WatchedModel() => PropertyChanged += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => { });

                [ObservableProperty]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            public sealed partial class ListModel : ObservableObject
            {
                public ListModel() => Items.CollectionChanged += (_, _) => Count++;

                public ObservableCollection<int> Items { get; } = [];

                public int Count { get; private set; }

                [RelayCommand]
                private void Add() => Items.Add(1);
            }

            public abstract class PlainBase : ObservableObject;

            public sealed partial class PlainModel : PlainBase
            {
                [ObservableProperty]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;

                [RelayCommand]
                private void Raise() => OnPropertyChanged(nameof(Page));
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-423")]
    public void AReferencedProjectsSourcesBindAsItsCompilerBoundThem()
    {
        var bound = ToolkitStubs.Project([Symbols, Shadowed])
            .Source("namespace App { public sealed class Window { } }")
            .ReferencedProject("Shop.Modules", "/define:NATIVE")
            .ReferencedSource("Symbols.cs", Symbols)
            .ReferencedSource("Shadowed.cs", Shadowed)
            .Xaml("Pages/symbols/Page.axaml", """<StackPanel><Button Command="{Binding NativeCommand}" /><Button Command="{Binding WebCommand}" /></StackPanel>""", "SymbolModel")
            .Xaml("Pages/shadow/Page.axaml", """<Button Command="{Binding ShadowCommand}" />""", "ShadowModel")
            .Run();
        var aliased = ToolkitStubs.Project(["namespace App.Models { public sealed class TimeWindow { } }"])
            .Source("""
                using Avalonia.Controls;

                namespace App.Models
                {
                    public sealed class OwnModel
                    {
                        public object? Anchor { get; private set; }

                        public void Pop() => Anchor = new Window();
                    }
                }
                """)
            .ReferencedSource("TimeWindow.cs", "namespace App.Models { public sealed class TimeWindow { } }")
            .ReferencedSource("obj/Shop.Modules.GlobalUsings.g.cs", "global using Window = App.Models.TimeWindow;")
            .Xaml("Pages/own/Page.axaml", """<Button Command="{Binding Pop}" />""", "OwnModel")
            .Run();
        var pages = bound.Pages(out _);

        Assert.Equal(["WebCommand"], Assert.Single(pages, page => page.Route == "/symbols").AnywhereCommands);
        Assert.Empty(Assert.Single(pages, page => page.Route == "/shadow").AnywhereCommands);
        Assert.Empty(Assert.Single(aliased.Pages(out _)).AnywhereCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-424")]
    public void CodeThatDoesNotBindIsNotFollowed()
    {
        var result = ToolkitStubs.Project([Chained, ChainedGenerated])
            .Source("""
                namespace App.Models
                {
                    public sealed partial class AppModel
                    {
                        public string Target { get; private set; } = "";

                        public void Load() => Refresh();

                        public void Go() => Target = Aioros.Generated.Routes.Chain();
                    }
                }
                """)
            .Generated("namespace App.Models { public sealed partial class AppModel { private void Refresh() { } } }")
            .ReferencedSource("Chained.cs", Chained)
            .Xaml("Pages/chain/Page.axaml", """
                <StackPanel>
                  <Button Command="{Binding ChainCommand}" />
                  <Button Command="{Binding RelayCommand}" />
                  <Button Command="{Binding RecaptionCommand}" />
                  <Button Command="{Binding ForwardCommand}" />
                  <Button Command="{Binding ForeignCommand}" />
                  <Button Command="{Binding PaintCommand}" />
                </StackPanel>
                """, "ChainModel")
            .Xaml("Pages/own/Page.axaml", """<StackPanel><Button Command="{Binding Load}" /><Button Command="{Binding Go}" /></StackPanel>""", "AppModel")
            .Run();
        var pages = result.Pages(out _);

        Assert.Equal(["RelayCommand"], Assert.Single(pages, page => page.Route == "/chain").AnywhereCommands);
        Assert.Equal(["Go()"], Assert.Single(pages, page => page.Route == "/own").AnywhereCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-425")]
    public void AReferencedProjectsAccessTheAppCannotSeeIsFollowedOrRefused()
    {
        const string Page = """<StackPanel><Button Command="{Binding InternalCommand}" /><Button Command="{Binding PlainCommand}" /><Button Command="{Binding AliasedCommand}" /></StackPanel>""";
        var library = Aliased.Replace("extern alias Ui;", string.Empty, StringComparison.Ordinal).Replace("Ui::", string.Empty, StringComparison.Ordinal);
        var internals = ToolkitStubs.Project([Access, library], Platform)
            .ReferencedSource("Access.cs", Access)
            .Xaml("Pages/access/Page.axaml", Page, "AccessModel")
            .Run();
        var alias = ToolkitStubs.Project([Access, library], Platform)
            .ReferencedProject("Shop.Modules", "/reference:Ui=/refs/Shop.Platform.dll")
            .ReferencedSource("Access.cs", Access)
            .ReferencedSource("Aliased.cs", Aliased)
            .Xaml("Pages/access/Page.axaml", Page, "AccessModel")
            .Run();

        Assert.Equal(["PlainCommand"], Assert.Single(internals.Pages(out _)).AnywhereCommands);
        Assert.DoesNotContain("AliasedCommand", Assert.Single(alias.Pages(out _)).AnywhereCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-426")]
    public void AModelsChangeNotificationIsPartOfTheCommand()
    {
        var generated = string.Concat(Models.Select(model => $$"""
            namespace App.Models
            {
                public sealed partial class {{model}}Model
                {
                    private int _page;
                    public partial int Page { get => _page; set => SetProperty(ref _page, value); }
                }
            }
            """));
        var harness = ToolkitStubs.Project([Notified, generated]).ReferencedSource("Notified.cs", Notified);
        foreach (var model in Models)
        {
            harness = harness.Xaml($"Pages/{model.ToLowerInvariant()}/Page.axaml", """<StackPanel><Button Command="{Binding NextCommand}" /><Button Command="{Binding RaiseCommand}" /></StackPanel>""", model + "Model");
        }

        var pages = harness.Xaml("Pages/list/Page.axaml", """<Button Command="{Binding AddCommand}" />""", "ListModel").Run().Pages(out _);

        Assert.Equal(["NextCommand", "RaiseCommand"], Assert.Single(pages, page => page.Route == "/plain").AnywhereCommands);
        Assert.All(pages.Where(page => page.Route != "/plain"), page => Assert.Empty(page.AnywhereCommands));
    }
}
