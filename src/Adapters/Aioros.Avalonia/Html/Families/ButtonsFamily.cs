using System.Collections.Immutable;
using Aioros.Avalonia.Forms;
using Aioros.Avalonia.Html.Writers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Aioros.Avalonia.Html.Families;

internal static class ButtonsFamily
{
    public static ImmutableArray<IControlWriter> Writers { get; } =
    [
        new ControlWriter<Aioros.Markup.FilePicker>(FilePickerWriters.WriteFilePicker) { Looks = true },
        new ControlWriter<ToggleSwitch>(ToggleWriters.WriteToggleSwitch) { Looks = true },
        new ControlWriter<CheckBox>(ToggleWriters.WriteThreeState, check => check.IsThreeState) { Looks = true },
        new ControlWriter<CheckBox>(InputWriters.WriteCheckBox) { Looks = true },
        new ControlWriter<RadioButton>(ToggleWriters.WriteRadioButton) { Looks = true },
        new ControlWriter<ToggleButton>(ToggleWriters.WriteToggleButton) { Looks = true },
        new ControlWriter<HyperlinkButton>(ButtonWriters.WriteLink) { Looks = true },
        new ControlWriter<DropDownButton>(SplitWriters.WriteDropDown) { Looks = true },
        new ControlWriter<RepeatButton>(ButtonWriters.WriteButton) { Looks = true },
        new ControlWriter<Button>(ButtonWriters.WriteButton) { Looks = true },
        new ControlWriter<SplitButton>(SplitWriters.WriteSplitButton) { Looks = true },
        new ControlWriter<ButtonSpinner>(SplitWriters.WriteButtonSpinner) { Looks = true },
    ];

    public static ImmutableArray<IFieldBinder> Binders { get; } =
    [
        new FieldBinder<CheckBox>(ToggleWriters.BindCheckBox),
        new FieldBinder<RadioButton>(ToggleWriters.BindRadio),
        new FieldBinder<ToggleButton>((toggle, value) => toggle.IsChecked = toggle.IsEffectivelyEnabled ? value is not null : toggle.IsChecked),
        new FieldBinder<ToggleSplitButton>((toggle, value) => toggle.IsChecked = toggle.IsEffectivelyEnabled ? value is not null : toggle.IsChecked),
        new FieldBinder<ButtonSpinner>(SplitWriters.BindSpinner),
    ];
}
