using Avalonia;
using Avalonia.Controls;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>A control that fails once it is measured, as a control whose layout throws.</summary>
public sealed class MeasureFails : Control
{
    protected override Size MeasureOverride(Size availableSize) => throw new InvalidOperationException("MeasureFails cannot be measured");
}
