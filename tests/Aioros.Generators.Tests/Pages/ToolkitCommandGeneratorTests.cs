namespace Aioros.Generators.Tests.Pages;

public sealed class ToolkitCommandGeneratorTests
{
    private const string Modules = """
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Input;

        namespace App.Models
        {
            public static class ViewState
            {
                public static Avalonia.AvaloniaObject? Owner { get; set; }
            }

            public interface ICart
            {
                Task AddAsync(string item);
            }

            public sealed class MemoryCart : ICart
            {
                private readonly List<string> _items = [];

                public Task AddAsync(string item)
                {
                    _items.Add(item);
                    return Task.CompletedTask;
                }
            }

            public interface IPainter
            {
                void Paint();
            }

            public sealed class DispatchedPainter : IPainter
            {
                public void Paint() => Avalonia.Threading.Dispatcher.UIThread.Post(() => { });
            }

            public static class Paging
            {
                public static int Clamp(int page) => page < 1 ? 1 : page;
            }

            public sealed record Item(string Name);

            public sealed partial class ShopModel(ICart cart, IPainter painter) : ObservableObject
            {
                [ObservableProperty]
                public partial string Search { get; set; } = "";

                [ObservableProperty]
                public partial int Page { get; set; }

                public List<Item> Items { get; } = [new Item("first")];

                [RelayCommand]
                private void Save()
                {
                    Page = 1;
                    OnPropertyChanged(string.Empty);
                }

                [RelayCommand]
                private async Task AddAsync()
                {
                    await cart.AddAsync(Search);
                    Page = Paging.Clamp(Page + 1);
                }

                [RelayCommand]
                private void Open(string name) => Search = name;

                [RelayCommand(CanExecute = nameof(CanNext))]
                private void Next() => Page++;

                private bool CanNext() => Page < 10;

                [RelayCommand]
                private void Tint() => _ = new Avalonia.Media.SolidColorBrush(default);

                [RelayCommand]
                private void Paint() => painter.Paint();
            }
        }
        """;

    private const string Generated = """
        namespace App.Models
        {
            public sealed partial class ShopModel
            {
                private int _page;
                public partial string Search { get => field; set => SetProperty(ref field, value); }
                public partial int Page { get => _page; set => SetProperty(ref _page, value); }
                public System.Windows.Input.ICommand SaveCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Save);
                public System.Windows.Input.ICommand AddCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(() => _ = AddAsync());
                public System.Windows.Input.ICommand OpenCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(() => Open(""));
                public System.Windows.Input.ICommand NextCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Next, CanNext);
                public System.Windows.Input.ICommand TintCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Tint);
                public System.Windows.Input.ICommand PaintCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Paint);
            }
        }
        """;

    private const string Page = """
        <StackPanel>
          <Button Command="{Binding SaveCommand}" />
          <Button Command="{Binding AddCommand}" />
          <Button Command="{Binding NextCommand}" />
          <Button Command="{Binding TintCommand}" />
          <Button Command="{Binding PaintCommand}" />
          <ItemsControl ItemsSource="{Binding Items}">
            <ItemsControl.ItemTemplate>
              <DataTemplate x:DataType="vm:Item">
                <Button Command="{Binding $parent[UserControl].((vm:ShopModel)DataContext).OpenCommand}" CommandParameter="{Binding Name}" />
              </DataTemplate>
            </ItemsControl.ItemTemplate>
          </ItemsControl>
        </StackPanel>
        """;

    private static GeneratorHarness Harness(string library = "") => new GeneratorHarness()
        .Library("Avalonia.Base", ToolkitStubs.Avalonia, Libraries.Framework)
        .Library("CommunityToolkit.Mvvm", ToolkitStubs.Toolkit, Libraries.Framework)
        .Library("Shop.Modules", Modules + Generated + library, Libraries.FrameworkAndLibraries)
        .Xaml("Pages/shop/Page.axaml", Page, "ShopModel");

    [Fact]
    [Trait("AC", "GENERATOR-420")]
    public void CommandsOfAReferencedProjectsModelsAreReadFromItsSources()
    {
        var result = Harness()
            .ReferencedSource("Models.cs", Modules)
            .ReferencedSource("obj/Shop.Modules.GlobalUsings.g.cs", "global using System;")
            .Run();
        var page = Assert.Single(result.Pages(out _), page => page.Route == "/shop");

        Assert.Empty(result.WarningsAsErrors());
        Assert.Equal(["AddCommand", "NextCommand", "SaveCommand", "^1.OpenCommand"], page.AnywhereCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-421")]
    public void CommandsOfAReferencedProjectThatMayTouchAvaloniaAreNotListed()
    {
        var read = Harness().ReferencedSource("Models.cs", Modules).Run();
        var unread = Harness().Run();
        var unbound = Harness().ReferencedSource("Models.cs", Modules).ReferencedSource("Missing.cs", "namespace App.Models { public static class Lost { public static Missing.Kind? Kind { get; set; } } }").Run();

        Assert.Equal(["AddCommand", "NextCommand", "SaveCommand", "^1.OpenCommand"], Assert.Single(read.Pages(out _)).AnywhereCommands);
        Assert.Empty(Assert.Single(unread.Pages(out _)).AnywhereCommands);
        Assert.Empty(Assert.Single(unbound.Pages(out _)).AnywhereCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-422")]
    public void ACommandThatSetsAPropertyRunsThePropertysSetter()
    {
        var result = new GeneratorHarness()
            .Library("Avalonia.Base", ToolkitStubs.Avalonia, Libraries.Framework)
            .Library("CommunityToolkit.Mvvm", ToolkitStubs.Toolkit, Libraries.Framework)
            .Source("""
                using CommunityToolkit.Mvvm.ComponentModel;
                using CommunityToolkit.Mvvm.Input;

                namespace App.Models
                {
                    public sealed partial class FormModel : ObservableObject
                    {
                        private string _name = "";

                        public string Name
                        {
                            get => _name;
                            set
                            {
                                _name = value;
                                _ = new Avalonia.Media.SolidColorBrush(default);
                            }
                        }

                        [ObservableProperty]
                        public partial string Title { get; set; }

                        [ObservableProperty]
                        private string _caption = "";

                        [ObservableProperty]
                        public partial int Count { get; set; }

                        public int Seen { get; private set; }

                        partial void OnTitleChanged(string value) => _ = new Avalonia.Media.SolidColorBrush(default);

                        partial void OnCaptionChanging(string value) => _ = new Avalonia.Media.SolidColorBrush(default);

                        partial void OnCountChanged(int value) => Seen = value;

                        [RelayCommand]
                        private void Rename() => Name = "renamed";

                        [RelayCommand]
                        private void Retitle() => Title = "retitled";

                        [RelayCommand]
                        private void Recaption() => Caption = "recaptioned";

                        [RelayCommand]
                        private void Recount() => Count++;
                    }
                }
                """)
            .Generated("""
                namespace App.Models
                {
                    public sealed partial class FormModel
                    {
                        private string _title = "";
                        private int _count;
                        public partial string Title { get => _title; set { _title = value; OnTitleChanged(value); } }
                        public string Caption { get => _caption; set { OnCaptionChanging(value); _caption = value; } }
                        public partial int Count { get => _count; set { _count = value; OnCountChanged(value); } }
                        partial void OnTitleChanged(string value);
                        partial void OnCaptionChanging(string value);
                        partial void OnCountChanged(int value);
                        public System.Windows.Input.ICommand RenameCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Rename);
                        public System.Windows.Input.ICommand RetitleCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Retitle);
                        public System.Windows.Input.ICommand RecaptionCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Recaption);
                        public System.Windows.Input.ICommand RecountCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Recount);
                    }
                }
                """)
            .Xaml("Pages/form/Page.axaml", """
                <StackPanel>
                  <Button Command="{Binding RenameCommand}" />
                  <Button Command="{Binding RetitleCommand}" />
                  <Button Command="{Binding RecaptionCommand}" />
                  <Button Command="{Binding RecountCommand}" />
                </StackPanel>
                """, "FormModel")
            .Run();
        var page = Assert.Single(result.Pages(out _), page => page.Route == "/form");

        Assert.Empty(result.WarningsAsErrors());
        Assert.Equal(["RecountCommand"], page.AnywhereCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-427")]
    public void ReadingAPropertyCommunityToolkitGeneratesReadsItsField()
    {
        var result = new GeneratorHarness()
            .Library("Avalonia.Base", ToolkitStubs.Avalonia, Libraries.Framework)
            .Library("CommunityToolkit.Mvvm", ToolkitStubs.Toolkit, Libraries.Framework)
            .Source("""
                using System.Linq;
                using CommunityToolkit.Mvvm.ComponentModel;
                using CommunityToolkit.Mvvm.Input;

                namespace App.Models
                {
                    public sealed record Profile(string Name, int Length);

                    public sealed record Status(string Name);

                    public sealed class LoudAttribute : System.ComponentModel.DataAnnotations.ValidationAttribute
                    {
                        public override bool IsValid(object? value)
                        {
                            Avalonia.Threading.Dispatcher.UIThread.Post(() => { });
                            return true;
                        }
                    }

                    public sealed partial class SettingsModel : ObservableObject
                    {
                        [ObservableProperty]
                        [NotifyDataErrorInfo]
                        [Loud]
                        private string _name = "";

                        [ObservableProperty]
                        private string _saved = "";

                        [ObservableProperty]
                        private string _status = "";

                        [ObservableProperty]
                        private Avalonia.Threading.Dispatcher _ui = Avalonia.Threading.Dispatcher.UIThread;

                        public Profile? Last { get; private set; }

                        public string[] Options { get; } = ["open", "done"];

                        [RelayCommand]
                        private void Save()
                        {
                            Last = new Profile(Name.Trim() + Options.First(option => option == Status), this.Name.Length + Saved.Length);
                            Saved = "Changes saved.";
                        }

                        [RelayCommand]
                        private void Rename() => Name = Saved.ToUpperInvariant();

                        [RelayCommand]
                        private void Dispatch() => Ui.Post(() => { });

                        [RelayCommand]
                        private void Lost() => Saved = Saved.Missing();
                    }
                }
                """)
            .Generated("""
                namespace App.Models
                {
                    public static class Lost
                    {
                        public static string Missing(this string value) => value;
                    }

                    public sealed partial class SettingsModel
                    {
                        public string Name { get => _name; set => SetProperty(ref _name, value); }
                        public string Saved { get => _saved; set => SetProperty(ref _saved, value); }
                        public string Status { get => _status; set => SetProperty(ref _status, value); }
                        public Avalonia.Threading.Dispatcher Ui { get => _ui; set => SetProperty(ref _ui, value); }
                        public System.Windows.Input.ICommand SaveCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Save);
                        public System.Windows.Input.ICommand RenameCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Rename);
                        public System.Windows.Input.ICommand DispatchCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Dispatch);
                        public System.Windows.Input.ICommand LostCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Lost);
                    }
                }
                """)
            .Xaml("Pages/settings/Page.axaml", """
                <StackPanel>
                  <Button Command="{Binding SaveCommand}" />
                  <Button Command="{Binding RenameCommand}" />
                  <Button Command="{Binding DispatchCommand}" />
                  <Button Command="{Binding LostCommand}" />
                </StackPanel>
                """, "SettingsModel")
            .Run();
        var page = Assert.Single(result.Pages(out _), page => page.Route == "/settings");

        Assert.Equal(["SaveCommand"], page.AnywhereCommands);
    }
}
