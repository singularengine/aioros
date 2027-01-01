using System.Collections.Immutable;
using Aioros.Avalonia.Forms;
using Aioros.Avalonia.Html.Writers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Aioros.Avalonia.Html.Families;

internal static class TextFamily
{
    public static ImmutableArray<IControlWriter> Writers { get; } =
    [
        new ControlWriter<SelectableTextBlock>(TextWriters.WriteSelectable) { Looks = true },
        new ControlWriter<AccessText>(TextWriters.WriteAccessText) { Looks = true },
        new ControlWriter<TextBlock>(TextWriters.WriteTextBlock) { Looks = true },
        new ControlWriter<Label>(TextWriters.WriteLabel) { Looks = true },
        new ControlWriter<MaskedTextBox>(TextInputWriters.WriteMaskedTextBox, box => box.MaskProvider is not null) { Looks = true },
        new ControlWriter<TextBox>(TextInputWriters.WriteTextBox) { Looks = true },
        new ControlWriter<NumericUpDown>(TextInputWriters.WriteNumericUpDown) { Looks = true },
        new ControlWriter<AutoCompleteBox>(TextInputWriters.WriteAutoCompleteBox) { Looks = true },
        new ControlWriter<ColorPicker>(ColorWriters.WriteColorPicker) { Looks = true },
        new ControlWriter<global::Avalonia.Controls.Primitives.ColorSpectrum>(ColorPartWriters.Write, ColorPartWriters.Writes) { Looks = true },
        new ControlWriter<global::Avalonia.Controls.Primitives.ColorSlider>(ColorPartWriters.WriteSlider) { Looks = true },
    ];

    public static ImmutableArray<IFieldBinder> Binders { get; } =
    [
        new FieldBinder<TextBox>((box, value) =>
        {
            box.Text = TextInputWriters.Posted(box.Text, value);
            DatePickerPosts.Typed(box);
        }),
        new FieldBinder<NumericUpDown>(TextInputWriters.BindNumber),
        new FieldBinder<AutoCompleteBox>((box, value) => box.Text = TextInputWriters.Posted(box.Text, value)),
        new FieldBinder<ColorPicker>(ColorWriters.BindColor),
    ];
}
