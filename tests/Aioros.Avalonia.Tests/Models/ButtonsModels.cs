using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class Toggles : ObservableObject
{
    [ObservableProperty]
    public partial bool Bold { get; set; } = true;

    [ObservableProperty]
    public partial bool Italic { get; set; }

    [ObservableProperty]
    public partial bool? Mixed { get; set; } = true;

    public List<SpinDirection> Spins { get; } = [];

    public int Repeats { get; private set; }

    public int Sends { get; private set; }

    [RelayCommand]
    private void Repeat() => Repeats++;

    [RelayCommand]
    private void Send() => Sends++;
}

public sealed partial class Choices : ObservableObject
{
    [ObservableProperty]
    public partial bool Small { get; set; }

    [ObservableProperty]
    public partial bool Medium { get; set; } = true;

    [ObservableProperty]
    public partial bool Large { get; set; }

    [ObservableProperty]
    public partial bool Red { get; set; } = true;

    [ObservableProperty]
    public partial bool Blue { get; set; }
}

public sealed class SpinProbe : ButtonSpinner
{
    public SpinProbe() => Spin += (_, args) => (DataContext as Toggles)?.Spins.Add(args.Direction);

    protected override Type StyleKeyOverride => typeof(ButtonSpinner);
}

/// <summary>A button that marks itself <c>:bare</c> when its template is applied without content, as Ursa's <c>IconButton</c> takes <c>:empty-content</c>.</summary>
public sealed class Marked : global::Avalonia.Controls.Button
{
    protected override Type StyleKeyOverride => typeof(global::Avalonia.Controls.Button);

    protected override void OnApplyTemplate(global::Avalonia.Controls.Primitives.TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        PseudoClasses.Set(":bare", Content is null);
    }
}

public enum Sized
{
    Small,
    Medium,
    Large,
}

public sealed partial class SizedChoice : ObservableObject
{
    [ObservableProperty]
    public partial Sized Size { get; set; } = Sized.Medium;
}

public sealed class SizeIs : global::Avalonia.Data.Converters.IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        string.Equals(value?.ToString(), parameter as string, StringComparison.Ordinal);

    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        value is true && parameter is string name ? Enum.Parse(targetType, name) : global::Avalonia.Data.BindingOperations.DoNothing;
}

public sealed partial class ParityColumn : ObservableObject
{
    [ObservableProperty]
    public partial bool Shown { get; set; } = true;
}

public sealed partial class ParityModel : ObservableObject
{
    public IReadOnlyList<string> Plans { get; } = ["Free", "Pro", "Team"];

    public IReadOnlyList<ParityColumn> Columns { get; } = [new ParityColumn(), new ParityColumn()];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial string Title { get; set; } = "Report";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial bool Agree { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial string Plan { get; set; } = "Free";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial Sized Size { get; set; } = Sized.Medium;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial Sized Print { get; set; } = Sized.Small;

    public string Summary => $"{Title} {Agree} {Plan} {Size} {Print} {Columns[1].Shown}";
}

/// <summary>A form whose box another control follows, as a rule kept while its box is ticked.</summary>
public sealed partial class FollowedBox : ObservableObject
{
    [ObservableProperty]
    public partial bool Open { get; set; }

    [ObservableProperty]
    public partial bool Pinned { get; set; }

    [ObservableProperty]
    public partial bool Shown { get; set; }

    [ObservableProperty]
    public partial bool Bold { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Price))]
    public partial bool Yearly { get; set; }

    [ObservableProperty]
    public partial bool? Maybe { get; set; }

    [ObservableProperty]
    public partial bool Split { get; set; }

    [ObservableProperty]
    public partial bool Small { get; set; }

    [ObservableProperty]
    public partial bool Large { get; set; }

    public string Price => Yearly ? "$90 a year" : "$9 a month";

    public string Name { get; set; } = "Ada";
}

public sealed partial class Gated : ObservableObject
{
    [ObservableProperty]
    public partial bool CanEdit { get; set; }

    public System.Collections.Immutable.ImmutableList<string> Deleted { get; private set; } = [];

    [RelayCommand]
    private void Delete(string what) => Deleted = Deleted.Add(what);
}

public sealed partial class LockedChoices : ObservableObject
{
    [ObservableProperty]
    public partial bool CanEdit { get; set; }

    [ObservableProperty]
    public partial int Index { get; set; }

    [ObservableProperty]
    public partial int Pick { get; set; }

    [ObservableProperty]
    public partial double Amount { get; set; } = 1;

    [ObservableProperty]
    public partial DateTime? Day { get; set; } = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

    [ObservableProperty]
    public partial global::Avalonia.Media.Color Tint { get; set; } = global::Avalonia.Media.Colors.Blue;

    [ObservableProperty]
    public partial bool First { get; set; }

    [ObservableProperty]
    public partial bool Second { get; set; }

    public string State => string.Join('|', Index, Pick, Amount.ToString(System.Globalization.CultureInfo.InvariantCulture), Day?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), Tint, First, Second);
}

public sealed partial class Checklist : ObservableObject
{
    [ObservableProperty]
    public partial bool Done { get; set; }

    public string? Toggled { get; private set; }

    [RelayCommand]
    private void Toggle(string id)
    {
        Toggled = id;
        Done = !Done;
    }
}

public sealed partial class Manuscript : ObservableObject
{
    [ObservableProperty]
    public partial string Text { get; set; } = "hello world";

    [ObservableProperty]
    public partial int SelectionStart { get; set; }

    [ObservableProperty]
    public partial int SelectionEnd { get; set; }

    [RelayCommand]
    private void Bold() => Text = Text[..SelectionStart] + "**" + Text[SelectionStart..SelectionEnd] + "**" + Text[SelectionEnd..];
}

/// <summary>A card graded by four buttons whose parameters are numbers, as the lab's Lexicon grades its cards.</summary>
public sealed partial class Graded : ObservableObject
{
    public System.Collections.Immutable.ImmutableList<int> Grades { get; private set; } = [];

    [RelayCommand(CanExecute = nameof(CanGrade))]
    private void Grade(int grade) => Grades = Grades.Add(grade);

    private static bool CanGrade(int grade) => grade != 3;
}

/// <summary>A gauge whose arc the model sweeps, as the lab's Tidewater draws its tide ring.</summary>
public sealed class Swept
{
    public double Sweep { get; init; }

    public double Start { get; init; } = -90;
}

/// <summary>A route the model gives as text, parsed into points by a converter, as the lab's Waypoint draws its routes.</summary>
public sealed class Routed
{
    public static readonly global::Avalonia.Data.Converters.IValueConverter Parse = new global::Avalonia.Data.Converters.FuncValueConverter<string?, global::Avalonia.Collections.AvaloniaList<global::Avalonia.Point>>(text =>
        [.. (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(static pair => global::Avalonia.Point.Parse(pair))]);

    public string Route { get; init; } = string.Empty;
}

/// <summary>The routes of a map, each drawn by an item template.</summary>
public sealed class RouteMap
{
    public IReadOnlyList<Routed> Routes { get; init; } = [];
}
