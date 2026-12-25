using System.Collections.Immutable;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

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
