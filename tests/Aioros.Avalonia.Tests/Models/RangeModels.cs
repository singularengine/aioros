using Avalonia.Controls.Primitives;
using Avalonia.Input;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Aioros.Avalonia.Tests.Models;

public sealed class Knob : RangeBase
{
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        Value += e.Key == Key.Up ? SmallChange : 0;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        Value += e.Delta.Y * SmallChange;
    }
}

public sealed partial class Mixer : ObservableObject
{
    [ObservableProperty]
    public partial double Tempo { get; set; } = 120;
}
