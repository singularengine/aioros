using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class Download(string label) : ObservableObject
{
    public string Label { get; } = label;

    public int Downloads { get; private set; }

    public static Download First { get; } = new("Download");

    public static Download Other { get; } = new("Downloaded · 42 MB");

    [RelayCommand]
    private void Start() => Downloads++;
}

public sealed class Zoomed(double zoom, double angle)
{
    public double Zoom { get; } = zoom;

    public double Angle { get; } = angle;

    public static Zoomed First { get; } = new(1, 0);

    public static Zoomed Other { get; } = new(0.75, 90);
}

public static class Zooms
{
    public static FuncValueConverter<double, ITransform> Scale { get; } = new(zoom => new ScaleTransform(zoom, zoom));

    public static FuncValueConverter<double, ITransform> Turn { get; } = new(angle => new RotateTransform(angle));
}

public abstract class FormPart(string label)
{
    public string Label { get; } = label;

    public virtual object? Settings => null;
}

public sealed class TextPartViewModel(string label, string hint) : FormPart(label)
{
    public string Hint { get; } = hint;
}

public sealed class ChoicePartViewModel(string label, string options) : FormPart(label)
{
    public string Options { get; } = options;

    public override object? Settings { get; } = new ChoiceSettingsViewModel(options);
}

public sealed class NumberPartViewModel(string label) : FormPart(label)
{
    public override object? Settings { get; } = new RangeSettingsViewModel(0);
}

public sealed record ChoiceSettingsViewModel(string Options);

public sealed record RangeSettingsViewModel(int Lowest);

public sealed class PartViews : IDataTemplate
{
    public Control? Build(object? param) => param switch
    {
        TextPartViewModel => new StackPanel { Children = { Shown(nameof(FormPart.Label)), Shown(nameof(TextPartViewModel.Hint)) } },
        ChoicePartViewModel => new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { Shown(nameof(FormPart.Label)), Shown(nameof(ChoicePartViewModel.Options)) } },
        ChoiceSettingsViewModel => new Border { Padding = new Thickness(6), Child = Shown(nameof(ChoiceSettingsViewModel.Options)) },
        _ => new TextBlock { Text = param?.GetType().Name },
    };

    public bool Match(object? data) => data?.GetType().Name.EndsWith("ViewModel", StringComparison.Ordinal) == true && data.GetType().Namespace == typeof(PartViews).Namespace;

    private static TextBlock Shown(string path) => new() { [!TextBlock.TextProperty] = new Binding(path) };
}

public sealed class PartSheet(FormPart selected, params FormPart[] parts)
{
    public FormPart Selected { get; } = selected;

    public IReadOnlyList<FormPart> Parts { get; } = parts;

    public static PartSheet First { get; } = new(new TextPartViewModel("Name", "As on your ticket"), new TextPartViewModel("Email", "We send the receipt"), new ChoicePartViewModel("Deck", "Upper, Lower"));

    public static PartSheet Other { get; } = new(new ChoicePartViewModel("Seats", "Window, Aisle"), new ChoicePartViewModel("Meal", "Fish, Pasta"), new TextPartViewModel("Notes", "Anything else"), new ChoicePartViewModel("Bags", "One, Two"));

    public static PartSheet Unheld { get; } = new(new NumberPartViewModel("Age"), new TextPartViewModel("Name", "As on your ticket"));
}

public sealed class Stall(string first)
{
    public string First { get; } = first;

    public static Stall Bread { get; } = new("Bread and grains");

    public static Stall Fish { get; } = new("Fish & chips");

    public static Stall Empty { get; } = new(string.Empty);
}

public sealed class Stage(object? current)
{
    public object? Current { get; } = current;
}

public sealed class StageShell(string choir, object? current)
{
    public string Choir { get; } = choir;

    public Stage Stage { get; } = new(current);
}

public sealed class Concert(string title, params string[] pieces)
{
    public string Title { get; } = title;

    public IReadOnlyList<string> Pieces { get; } = pieces;

    public static Concert Spring { get; } = new("Songs of the Estuary", "Heron at Dusk", "Kestrel Psalm");

    public static Concert Winter { get; } = new("Lanterns", "Ice Hymn", "Snow on Thrale", "Long Night");
}

public sealed class StageHost : TransitioningContentControl
{
    public static readonly StyledProperty<Stage?> StageProperty = AvaloniaProperty.Register<StageHost, Stage?>(nameof(Stage));

    public static readonly StyledProperty<object?> DefaultContentProperty = AvaloniaProperty.Register<StageHost, object?>(nameof(DefaultContent));

    public Stage? Stage
    {
        get => GetValue(StageProperty);
        set => SetValue(StageProperty, value);
    }

    public object? DefaultContent
    {
        get => GetValue(DefaultContentProperty);
        set => SetValue(DefaultContentProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TransitioningContentControl);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == StageProperty || change.Property == DefaultContentProperty)
        {
            Content = Stage?.Current is { } current ? View(current) : DefaultContent;
        }
    }

    private static StackPanel View(object current) => new()
    {
        DataContext = current,
        Children =
        {
            new TextBlock { [!TextBlock.TextProperty] = new Binding(nameof(Concert.Title)) },
            new ItemsControl { [!ItemsControl.ItemsSourceProperty] = new Binding(nameof(Concert.Pieces)) },
        },
    };
}

public sealed record Voice(string Name, double Share);

public sealed class Voices(params Voice[] all)
{
    public IReadOnlyList<Voice> All { get; } = all;

    public static Voices First { get; } = new(new("Soprano", 0.8), new("Alto", 0.4));

    public static Voices Other { get; } = new(new("Alto", 0.5), new("Soprano", 0.2), new("Alto", 0.9));

    public static Voices Unheld { get; } = new(new Voice("Tenor", 0.3));
}

public static class SectionLooks
{
    private static readonly Dictionary<string, IBrush> Colors = new()
    {
        ["Soprano"] = new SolidColorBrush(Color.Parse("#EC7F92")),
        ["Alto"] = new SolidColorBrush(Color.Parse("#E9BC6E")),
        ["Tenor"] = new SolidColorBrush(Color.Parse("#7FCBB9")),
    };

    public static IValueConverter Section { get; } = new FuncValueConverter<string, IBrush>(name => name is not null && Colors.TryGetValue(name, out var brush) ? brush : Brushes.Gray);
}
