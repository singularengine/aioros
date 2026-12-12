namespace Aioros.Generators.Tests.Pages;

public sealed class ToolkitCommandGeneratorTests
{
    private const string Avalonia = """
        namespace Avalonia
        {
            public class AvaloniaObject { }
        }

        namespace Avalonia.Media
        {
            public struct Color { }
            public sealed class SolidColorBrush : Avalonia.AvaloniaObject { public SolidColorBrush(Color color) { } }
        }

        namespace Avalonia.Threading
        {
            public sealed class Dispatcher
            {
                public static Dispatcher UIThread { get; } = new();
                public void Post(System.Action action) { }
            }
        }
        """;

    private const string Toolkit = """
        namespace CommunityToolkit.Mvvm.ComponentModel
        {
            [System.AttributeUsage(System.AttributeTargets.Field | System.AttributeTargets.Property)]
            public sealed class ObservablePropertyAttribute : System.Attribute { }

            public abstract class ObservableObject : System.ComponentModel.INotifyPropertyChanged
            {
                public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
                protected void OnPropertyChanged(string? name = null) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
                protected bool SetProperty<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
                {
                    field = value;
                    OnPropertyChanged(name);
                    return true;
                }
            }
        }

        namespace CommunityToolkit.Mvvm.Input
        {
            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class RelayCommandAttribute : System.Attribute { public string? CanExecute { get; init; } }

            public sealed class RelayCommand(System.Action execute, System.Func<bool>? canExecute = null) : System.Windows.Input.ICommand
            {
                public event System.EventHandler? CanExecuteChanged { add { } remove { } }
                public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;
                public void Execute(object? parameter) => execute();
            }
        }
        """;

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
                public partial string Search { get; set; }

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
                private string _search = "";
                private int _page;
                public partial string Search { get => _search; set => SetProperty(ref _search, value); }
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
        .Library("Avalonia.Base", Avalonia, Libraries.Framework)
        .Library("CommunityToolkit.Mvvm", Toolkit, Libraries.Framework)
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
        const string Helpers = """
            namespace App.Helpers
            {
                public static class Format { public static string Of(int page) => page.ToString(System.Globalization.CultureInfo.InvariantCulture); }
            }
            """;
        const string Formatted = """
            using App.Helpers;
            namespace App.Models
            {
                public static class Labels { public static string Page(int page) => Format.Of(page); }
            }
            """;

        var read = Harness().ReferencedSource("Models.cs", Modules).Run();
        var unread = Harness().Run();
        var unbound = Harness().ReferencedSource("Models.cs", Modules).ReferencedSource("Missing.cs", "namespace App.Models { public static class Lost { public static Missing.Kind? Kind { get; set; } } }").Run();
        var ambiguous = Harness(Helpers + Formatted.Replace("using App.Helpers;", string.Empty, StringComparison.Ordinal).Replace("=> Format.Of", "=> App.Helpers.Format.Of", StringComparison.Ordinal))
            .Source("global using App.Other; namespace App.Other { public static class Format { public static string Of(int page) => \"\"; } }")
            .ReferencedSource("Models.cs", Modules)
            .ReferencedSource("Helpers.cs", Helpers)
            .ReferencedSource("Labels.cs", Formatted)
            .Run();

        Assert.Equal(["AddCommand", "NextCommand", "SaveCommand", "^1.OpenCommand"], Assert.Single(read.Pages(out _)).AnywhereCommands);
        Assert.Empty(Assert.Single(unread.Pages(out _)).AnywhereCommands);
        Assert.Empty(Assert.Single(unbound.Pages(out _)).AnywhereCommands);
        Assert.Empty(Assert.Single(ambiguous.Pages(out _)).AnywhereCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-422")]
    public void ACommandThatSetsAPropertyRunsThePropertysSetter()
    {
        var result = new GeneratorHarness()
            .Library("Avalonia.Base", Avalonia, Libraries.Framework)
            .Library("CommunityToolkit.Mvvm", Toolkit, Libraries.Framework)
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
}
