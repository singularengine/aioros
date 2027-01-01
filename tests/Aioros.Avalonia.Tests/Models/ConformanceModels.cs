using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>A page of the conformance matrix: one set of bound values per case, each case's frame bound to its own.</summary>
public sealed class ConformancePage : Aioros.Pages.IPageModel
{
    public string Title => "Conformance";

    public IList<ConformanceValues> Cases { get; init; } = [];
}

/// <summary>The values a case binds, one property for each layout or look property the matrix can bind.</summary>
public sealed class ConformanceValues
{
    public double Width { get; set; } = double.NaN;

    public double Height { get; set; } = double.NaN;

    public double MinWidth { get; set; }

    public double MaxWidth { get; set; } = double.PositiveInfinity;

    public double MinHeight { get; set; }

    public double MaxHeight { get; set; } = double.PositiveInfinity;

    public double FontSize { get; set; } = 14;

    public HorizontalAlignment HorizontalAlignment { get; set; }

    public VerticalAlignment VerticalAlignment { get; set; }

    public HorizontalAlignment HorizontalContentAlignment { get; set; }

    public VerticalAlignment VerticalContentAlignment { get; set; }

    public Thickness Padding { get; set; }

    public Thickness Margin { get; set; }

    public bool ClipToBounds { get; set; }

    public TextWrapping TextWrapping { get; set; }

    public TextTrimming TextTrimming { get; set; } = TextTrimming.None;

    public bool IsEnabled { get; set; } = true;

    public IReadOnlyList<ConformanceRow> Rows { get; } = [new("Ada", 12), new("Grace", 7)];
}

/// <summary>A row of the items a case's list or grid shows.</summary>
public sealed record ConformanceRow(string Name, int Amount);

public sealed class ConformanceLedger
{
    public static ConformanceLedger Lengthy => new() { Rows = [new("Ada", 12), new("Grace Brewster Murray Hopper", 7)] };

    public IReadOnlyList<ConformanceRow> Rows { get; init; } = [new("Ada", 12), new("Grace", 7)];
}
