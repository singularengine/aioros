using System.Collections.Immutable;
using System.Globalization;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace Aioros.Avalonia.Tests.Models;

public sealed record Portion(double Amount, string Name);

public sealed class Kitchen(int servings, params Portion[] portions)
{
    public Kitchen()
        : this(4, new Portion(80, "flour"), new Portion(2, "eggs"))
    {
    }

    public int Servings { get; } = servings;

    public ImmutableArray<Portion> Portions { get; } = [.. portions];
}

/// <summary>An amount scaled by the servings, as a recipe scales each ingredient.</summary>
public sealed class Scaled : global::Avalonia.Data.Converters.IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [double amount, int servings] ? (amount * servings).ToString(CultureInfo.InvariantCulture) : "-";
}

public sealed class Reader(double size, double line, double blur)
{
    public Reader()
        : this(15, 24, 2)
    {
    }

    public double BodySize { get; } = size;

    public double BodyLine { get; } = line;

    public double Blur { get; } = blur;
}

/// <summary>A control that draws its level as a bar of its width and one tick per portion, from its own styled properties.</summary>
public sealed class LevelBar : Control
{
    public static readonly StyledProperty<double> LevelProperty = AvaloniaProperty.Register<LevelBar, double>(nameof(Level));

    public static readonly StyledProperty<IReadOnlyList<Portion>?> PortionsProperty = AvaloniaProperty.Register<LevelBar, IReadOnlyList<Portion>?>(nameof(Portions));

    public static readonly StyledProperty<double> SweepProperty = AvaloniaProperty.Register<LevelBar, double>(nameof(Sweep), 1);

    static LevelBar() => AffectsRender<LevelBar>(LevelProperty, PortionsProperty, SweepProperty);

    public double Sweep
    {
        get => GetValue(SweepProperty);
        set => SetValue(SweepProperty, value);
    }

    public double Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    public IReadOnlyList<Portion>? Portions
    {
        get => GetValue(PortionsProperty);
        set => SetValue(PortionsProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Red, new Rect(0, 0, Bounds.Width * Level * Sweep, Bounds.Height));
        foreach (var portion in Portions ?? [])
        {
            context.FillRectangle(Brushes.Blue, new Rect(portion.Amount, 0, 1, Bounds.Height));
        }
    }
}

public sealed class Meter(double level, params Portion[] portions)
{
    public Meter()
        : this(0.5, new Portion(10, "a"))
    {
    }

    public double Level { get; } = level;

    public ImmutableArray<Portion> Portions { get; } = [.. portions];
}

public sealed class Meters(params double[] levels)
{
    public Meters()
        : this(0.5, 0.25)
    {
    }

    public ImmutableArray<Meter> Items { get; } = [.. levels.Select(level => new Meter(level))];
}

/// <summary>A control whose render throws below a size, as a chart that clamps its labels into its width does.</summary>
public sealed class Fragile : Control
{
    public override void Render(DrawingContext context) =>
        context.FillRectangle(Brushes.Red, new Rect(0, 0, Math.Clamp(Bounds.Width, 34, Bounds.Width - 40), Bounds.Height));
}

public sealed class Split(double at)
{
    public Split()
        : this(50)
    {
    }

    public double At { get; } = at;

    public double Whole { get; } = 200;
}

/// <summary>The clip of the part of a 200-pixel-wide box right of a split given as a percentage of a width, as a before-and-after slider clips its layer.</summary>
public sealed class RightOf : global::Avalonia.Data.Converters.IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [double at, double whole] ? new RectangleGeometry(new Rect(whole * at / 100, 0, whole - (whole * at / 100), 100)) : null;
}

public sealed class Dishes(params string[] arts)
{
    public Dishes()
        : this("sun", "leaf")
    {
    }

    public ImmutableArray<string> Arts { get; } = [.. arts];
}

/// <summary>A dish's illustration by its name, a vector drawing as an app keeps its art in resources.</summary>
public sealed class ArtOf : global::Avalonia.Data.Converters.IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        "sun" => new DrawingImage(new GeometryDrawing { Brush = Brushes.Red, Geometry = new EllipseGeometry(new Rect(0, 0, 20, 20)) }),
        "leaf" => new DrawingImage(new GeometryDrawing { Brush = Brushes.Green, Geometry = new RectangleGeometry(new Rect(0, 0, 20, 10)) }),
        _ => null,
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>A step of a sequencer, lit while it is on, as Pulsar's step cells.</summary>
public sealed record Beat(bool IsOn);

/// <summary>A sequencer's row of steps.</summary>
public sealed class Sequence(params bool[] steps)
{
    public static Sequence First { get; } = new(true, false, false, true);

    public static Sequence Second { get; } = new(false, true, true, false);

    public static Sequence Seven { get; } = new(true, true, true, true, true, true, true);

    public ImmutableArray<Beat> Steps { get; } = [.. steps.Select(static on => new Beat(on))];
}

/// <summary>Avatars stacked along a row, overlapping by the spacing the model gives, as CpanelProof's team stack.</summary>
public sealed class Huddle(double spacing)
{
    public static Huddle Overlapping { get; } = new(-6);

    public static Huddle Apart { get; } = new(8);

    public double Spacing { get; } = spacing;

    public ImmutableArray<Beat> Steps { get; } = [new(true), new(false), new(true)];
}

/// <summary>A tile whose margin the model gives, in a stack that overlaps its tiles.</summary>
public sealed class Nudge(global::Avalonia.Thickness margin)
{
    public static Nudge Start { get; } = new(new(4, 0, 0, 0));

    public static Nudge Wide { get; } = new(new(10, 0, 2, 0));

    public global::Avalonia.Thickness Margin { get; } = margin;
}

/// <summary>A chat a strip of cards shows, kept by its id, as CpanelProof's working chats.</summary>
public sealed record StripChat(string Id, string Title);

/// <summary>A strip of four chat cards, each staggered in by its place.</summary>
public sealed class ChatStrip(params string[] titles)
{
    public static ChatStrip Four { get; } = new("Docs", "Demos", "Forge", "Pulse");

    public static ChatStrip Six { get; } = new("Docs", "Demos", "Forge", "Pulse", "Reef", "Tally");

    public System.Collections.ObjectModel.ObservableCollection<StripChat> Chats { get; } = [.. titles.Select(static title => new StripChat(title.ToLowerInvariant(), title))];
}

/// <summary>Pipelines shown as tabs whose chosen one is bound two way, and which records every tab its view writes back.</summary>
public sealed class ChosenTab(string? tab)
{
    private string? _tab = tab;

    public ImmutableArray<string> Tabs { get; } = ["Release", "Nightly", "Docs"];

    public List<string?> Written { get; } = [];

    public string? Tab
    {
        get => _tab;
        set
        {
            Written.Add(value);
            _tab = value;
        }
    }
}

/// <summary>A week whose chosen day is bound two way, and which records every day its view writes back.</summary>
public sealed class ChosenDay
{
    private int _day = 2;

    public ImmutableArray<Portion> Days { get; } = [new(1, "Mon"), new(2, "Tue"), new(3, "Wed"), new(4, "Thu")];

    public List<int> Written { get; } = [];

    public int Day
    {
        get => _day;
        set
        {
            Written.Add(value);
            _day = value;
        }
    }
}

/// <summary>A shelf whose Add button flies a box to its basket with animations its code runs, then pops the basket's count, as the lab's Catalog does.</summary>
public sealed class FlyingShelf : StackPanel
{
    private readonly Canvas _layer = new() { Width = 200, Height = 100 };

    private readonly TextBlock _count = new() { Text = "0" };

    public FlyingShelf()
    {
        var add = new Button { Content = "Add" };
        add.Click += (_, _) => _ = FlyAsync();
        Children.AddRange([add, _layer, _count]);
    }

    private static Animation Fade(double from, double to, int milliseconds) => new()
    {
        Duration = TimeSpan.FromMilliseconds(milliseconds),
        FillMode = FillMode.Forward,
        Children =
        {
            new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, from) } },
            new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, to) } },
        },
    };

    private async Task FlyAsync()
    {
        var flyer = new Border { Width = 20, Height = 20, Background = Brushes.Red };
        _layer.Children.Add(flyer);
        await Fade(1, 0.2, 650).RunAsync(flyer);
        _layer.Children.Remove(flyer);
        _count.Text = "1";
        await Fade(0, 1, 380).RunAsync(_count);
        _count.Text = "1 added";
    }
}

/// <summary>A chart that draws an axis 34 px in from its left to 10 px before its right, and a 10 px mark at its right end, as Vital's heart chart lays out its axis and labels.</summary>
public sealed class EdgeChart : Control
{
    public override void Render(DrawingContext context)
    {
        context.DrawLine(new Pen(Brushes.Gray, 2), new Point(34, 20), new Point(Bounds.Width - 10, 20));
        context.FillRectangle(Brushes.Red, new Rect(Bounds.Width - 10, 15, 10, 10));
    }
}

/// <summary>A clip from a split percentage and an element's bounds, as the lab's Darkroom clips its edited half.</summary>
public sealed class SplitClip : global::Avalonia.Data.Converters.IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        values is [double split, Rect bounds] ? new RectangleGeometry(new Rect(bounds.Width * split / 100, 0, bounds.Width * (1 - (split / 100)), bounds.Height)) : null;
}

public sealed class ClipSplit
{
    public double Split { get; set; } = 50;
}
