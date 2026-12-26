namespace Aioros.Avalonia.Tests.Models;

/// <summary>A workbook's sheet names, its tabs radios of one group across an items control's items, as the lab's Gridlock shows them.</summary>
public sealed class SheetTabs(params string[] sheets)
{
    public IReadOnlyList<string> Sheets { get; } = sheets;
}
