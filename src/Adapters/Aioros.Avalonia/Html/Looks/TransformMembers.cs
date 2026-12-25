using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// The members of a control's render transform that several style animations move at once (a fish's
/// <c>TranslateTransform.X</c> crossing the tank over 22 seconds while its <c>Y</c> bobs every 3), which Avalonia animates
/// each on its own: as two CSS animations of <c>transform</c> only the later one would play, so each member is a registered
/// custom property (<c>--aioros-m0x</c>, a number, so the browser interpolates it), each animation's key frames set the
/// members it moves, and the element's transform is composed of them (the group's last member first, since Avalonia applies its
/// first child first and CSS its last function), each member's own value when no animation sets it.
/// </summary>
internal static class TransformMembers
{
    public static string Composed(Transform transform, StyleSheet sheet) =>
        string.Join(' ', Parts(transform).Select((part, index) => Function(part, index, sheet)).Reverse());

    public static string Frame(Transform transform, Dictionary<AvaloniaProperty, object?> frame)
    {
        var declarations = new StringBuilder();
        foreach (var (part, index) in Parts(transform).Select((part, index) => (part, index)))
        {
            foreach (var (property, name) in Members(part))
            {
                if (frame.TryGetValue(property, out var value))
                {
                    declarations.Append(CultureInfo.InvariantCulture, $"{Variable(index, name)}:{CssValues.Num(Convert.ToDouble(value, CultureInfo.InvariantCulture))};");
                }
            }
        }

        return declarations.ToString();
    }

    private static Transforms Parts(Transform transform) => transform is TransformGroup group ? group.Children : [transform];

    private static string Function(Transform part, int index, StyleSheet sheet)
    {
        string Read(AvaloniaProperty property, string name, string unit)
        {
            var variable = Variable(index, name);
            var basis = part.GetBaseValue(property) is double value ? value : (double)part.GetValue(property)!;
            sheet.AddRule(variable, string.Create(CultureInfo.InvariantCulture, $"@property {variable}{{syntax:\"<number>\";inherits:false;initial-value:{CssValues.Num(basis)}}}\n"));
            return unit.Length == 0 ? $"var({variable})" : $"calc(var({variable})*1{unit})";
        }

        return part switch
        {
            TranslateTransform => $"translate({Read(TranslateTransform.XProperty, "x", "px")},{Read(TranslateTransform.YProperty, "y", "px")})",
            ScaleTransform => $"scale({Read(ScaleTransform.ScaleXProperty, "sx", string.Empty)},{Read(ScaleTransform.ScaleYProperty, "sy", string.Empty)})",
            RotateTransform => $"rotate({Read(RotateTransform.AngleProperty, "a", "deg")})",
            SkewTransform => $"skew({Read(SkewTransform.AngleXProperty, "kx", "deg")},{Read(SkewTransform.AngleYProperty, "ky", "deg")})",
            _ => CssValues.Matrix(part.Value),
        };
    }

    private static IEnumerable<(AvaloniaProperty Property, string Name)> Members(Transform part) => part switch
    {
        TranslateTransform => [(TranslateTransform.XProperty, "x"), (TranslateTransform.YProperty, "y")],
        ScaleTransform => [(ScaleTransform.ScaleXProperty, "sx"), (ScaleTransform.ScaleYProperty, "sy")],
        RotateTransform => [(RotateTransform.AngleProperty, "a")],
        SkewTransform => [(SkewTransform.AngleXProperty, "kx"), (SkewTransform.AngleYProperty, "ky")],
        _ => [],
    };

    private static string Variable(int index, string name) => "--aioros-m" + index.ToString(CultureInfo.InvariantCulture) + name;
}
