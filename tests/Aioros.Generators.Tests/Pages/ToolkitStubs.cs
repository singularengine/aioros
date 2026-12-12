namespace Aioros.Generators.Tests.Pages;

/// <summary>The parts of Avalonia and CommunityToolkit.Mvvm the command proof reads, compiled as the libraries an app references.</summary>
internal static class ToolkitStubs
{
    public const string Avalonia = """
        namespace Avalonia
        {
            public class AvaloniaObject { }
        }

        namespace Avalonia.Controls
        {
            public class Window : Avalonia.AvaloniaObject { }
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

    public const string Toolkit = """
        namespace CommunityToolkit.Mvvm.ComponentModel
        {
            [System.AttributeUsage(System.AttributeTargets.Field | System.AttributeTargets.Property)]
            public sealed class ObservablePropertyAttribute : System.Attribute { }

            [System.AttributeUsage(System.AttributeTargets.Field | System.AttributeTargets.Property | System.AttributeTargets.Class)]
            public sealed class NotifyPropertyChangedRecipientsAttribute : System.Attribute { }

            [System.AttributeUsage(System.AttributeTargets.Field | System.AttributeTargets.Property | System.AttributeTargets.Class)]
            public sealed class NotifyDataErrorInfoAttribute : System.Attribute { }

            public abstract class ObservableObject : System.ComponentModel.INotifyPropertyChanged, System.ComponentModel.INotifyPropertyChanging
            {
                public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
                public event System.ComponentModel.PropertyChangingEventHandler? PropertyChanging;
                protected virtual void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e) => PropertyChanged?.Invoke(this, e);
                protected virtual void OnPropertyChanging(System.ComponentModel.PropertyChangingEventArgs e) => PropertyChanging?.Invoke(this, e);
                protected void OnPropertyChanged(string? name = null) => OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(name));
                protected bool SetProperty<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
                {
                    OnPropertyChanging(new System.ComponentModel.PropertyChangingEventArgs(name));
                    field = value;
                    OnPropertyChanged(name);
                    return true;
                }
            }

            public abstract class ObservableValidator : ObservableObject
            {
                protected void ValidateAllProperties() { }
                protected void ValidateProperty(object? value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null) { }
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

    /// <summary>A view model library's harness: Avalonia, CommunityToolkit and, when given, a library that references Avalonia, then the project <c>Shop.Modules</c> compiled from these files.</summary>
    public static GeneratorHarness Project(string[] files, string platform = "")
    {
        var harness = new GeneratorHarness().Library("Avalonia.Base", Avalonia, Libraries.Framework).Library("CommunityToolkit.Mvvm", Toolkit, Libraries.Framework);
        return (platform.Length == 0 ? harness : harness.Library("Shop.Platform", platform, Libraries.FrameworkAndLibraries)).Library("Shop.Modules", files, Libraries.FrameworkAndLibraries);
    }
}
