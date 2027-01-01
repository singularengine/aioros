using System.Globalization;
using System.Text;
using Avalonia.Animation.Easings;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Looks;

internal static class CssValues
{
    public static string? Brush(IBrush? brush) => brush is ISolidColorBrush solid && solid.Color.A > 0
        ? Color(global::Avalonia.Media.Color.FromArgb((byte)(solid.Color.A * solid.Opacity), solid.Color.R, solid.Color.G, solid.Color.B))
        : null;

    public static string? Paint(IBrush? brush, global::Avalonia.Size size = default) => Brush(brush) ?? CssGradients.Of(brush, size) ?? ImageFills.Of(brush, size);

    /// <summary>
    /// A matrix as CSS: <c>matrix()</c> for an affine one, and <c>matrix3d()</c> for a projective one (a 3D rotation's,
    /// MEDIA-45), its perspective terms in the fourth column, where the browser divides by them as Skia does; those terms
    /// are a few thousandths, so they keep six decimals.
    /// </summary>
    public static string Matrix(global::Avalonia.Matrix matrix) => !matrix.ContainsPerspective()
        ? $"matrix({Num(matrix.M11)},{Num(matrix.M12)},{Num(matrix.M21)},{Num(matrix.M22)},{Num(matrix.M31)},{Num(matrix.M32)})"
        : $"matrix3d({Num(matrix.M11)},{Num(matrix.M12)},0,{Fine(matrix.M13)},{Num(matrix.M21)},{Num(matrix.M22)},0,{Fine(matrix.M23)},0,0,1,0,{Num(matrix.M31)},{Num(matrix.M32)},0,{Fine(matrix.M33)})";

    private static string Fine(double value) => (Math.Round(value, 6) + 0.0).ToString(CultureInfo.InvariantCulture);

    public static string Color(Color color) => color.A == 255
        ? string.Create(7, color.ToUInt32() & 0xFFFFFF, static (text, rgb) =>
        {
            text[0] = '#';
            rgb.TryFormat(text[1..], out _, "x6", CultureInfo.InvariantCulture);
        })
        : string.Create(CultureInfo.InvariantCulture, $"rgba({color.R},{color.G},{color.B},{Num(color.A / 255.0)})");

    public static string Transform(ITransform transform) => transform is global::Avalonia.Media.Transformation.TransformOperations operations
        ? string.Join(' ', operations.Operations.Select(Function))
        : Matrix(transform.Value);

    public static string Origin(global::Avalonia.RelativePoint origin) => origin.Unit == global::Avalonia.RelativeUnit.Relative
        ? $"{Num(origin.Point.X * 100)}% {Num(origin.Point.Y * 100)}%"
        : $"{Px(origin.Point.X)} {Px(origin.Point.Y)}";

    private static string Function(global::Avalonia.Media.Transformation.TransformOperation operation) => operation.Type switch
    {
        global::Avalonia.Media.Transformation.TransformOperation.OperationType.Translate => $"translate({Px(operation.Data.Translate.X)},{Px(operation.Data.Translate.Y)})",
        global::Avalonia.Media.Transformation.TransformOperation.OperationType.Scale => $"scale({Num(operation.Data.Scale.X)},{Num(operation.Data.Scale.Y)})",
        global::Avalonia.Media.Transformation.TransformOperation.OperationType.Rotate => $"rotate({Num(operation.Data.Rotate.Angle * 180 / Math.PI)}deg)",
        global::Avalonia.Media.Transformation.TransformOperation.OperationType.Skew => $"skew({Num(operation.Data.Skew.X * 180 / Math.PI)}deg,{Num(operation.Data.Skew.Y * 180 / Math.PI)}deg)",
        _ => Matrix(operation.Matrix),
    };

    public static string Px(double value) => Num(value) + "px";

    public static string Num(double value) => (Math.Round(value, 3) + 0.0).ToString(CultureInfo.InvariantCulture);

    public static string Ms(TimeSpan time) => Num(time.TotalMilliseconds) + "ms";

    public static string Hash(string text)
    {
        var hash = 2166136261u;
        foreach (var ch in text)
        {
            hash = (hash ^ ch) * 16777619u;
        }

        return hash.ToString("x8", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// An Avalonia easing as a CSS easing function: a spline as its <c>cubic-bezier</c>, the named curves as the
    /// <c>cubic-bezier</c> that draws them (easings.net), and any other easing as a <c>linear()</c> function sampled from it.
    /// </summary>
    public static string Ease(IEasing? easing) => easing switch
    {
        null => "ease",
        LinearEasing => "linear",
        SplineEasing spline => $"cubic-bezier({Num(spline.X1)},{Num(spline.Y1)},{Num(spline.X2)},{Num(spline.Y2)})",
        QuadraticEaseIn => "cubic-bezier(.11,0,.5,0)",
        QuadraticEaseOut => "cubic-bezier(.5,1,.89,1)",
        QuadraticEaseInOut => "cubic-bezier(.45,0,.55,1)",
        CubicEaseIn => "cubic-bezier(.32,0,.67,0)",
        CubicEaseOut => "cubic-bezier(.33,1,.68,1)",
        CubicEaseInOut => "cubic-bezier(.65,0,.35,1)",
        QuarticEaseIn => "cubic-bezier(.5,0,.75,0)",
        QuarticEaseOut => "cubic-bezier(.25,1,.5,1)",
        QuarticEaseInOut => "cubic-bezier(.76,0,.24,1)",
        QuinticEaseIn => "cubic-bezier(.64,0,.78,0)",
        QuinticEaseOut => "cubic-bezier(.22,1,.36,1)",
        QuinticEaseInOut => "cubic-bezier(.83,0,.17,1)",
        SineEaseIn => "cubic-bezier(.12,0,.39,0)",
        SineEaseOut => "cubic-bezier(.61,1,.88,1)",
        SineEaseInOut => "cubic-bezier(.37,0,.63,1)",
        ExponentialEaseIn => "cubic-bezier(.7,0,.84,0)",
        ExponentialEaseOut => "cubic-bezier(.16,1,.3,1)",
        ExponentialEaseInOut => "cubic-bezier(.87,0,.13,1)",
        CircularEaseIn => "cubic-bezier(.55,0,1,.45)",
        CircularEaseOut => "cubic-bezier(0,.55,.45,1)",
        CircularEaseInOut => "cubic-bezier(.85,0,.15,1)",
        BackEaseIn => "cubic-bezier(.36,0,.66,-.56)",
        BackEaseOut => "cubic-bezier(.34,1.56,.64,1)",
        BackEaseInOut => "cubic-bezier(.68,-.6,.32,1.6)",
        _ => $"linear({string.Join(',', Enumerable.Range(0, Samples + 1).Select(index => index == 0 ? "0" : index == Samples ? "1" : Num(easing.Ease((double)index / Samples))))})",
    };

    private const int Samples = 40;

    /// <summary>
    /// The text when it is a name a class, an id reference or a <c>--</c> custom name carries as it is (an ASCII letter or
    /// <c>_</c>, then letters, digits, <c>-</c> and <c>_</c>); nothing for any other text, which names nothing on the page.
    /// </summary>
    public static string? Name(string? text) =>
        text is { Length: > 0 } && (char.IsAsciiLetter(text[0]) || text[0] == '_') && text.AsSpan().IndexOfAnyExcept(NameCharacters) < 0 ? text : null;

    private static readonly System.Buffers.SearchValues<char> NameCharacters =
        System.Buffers.SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_");

    public static string Encode(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.AsSpan().IndexOfAny("&<>\"") < 0)
        {
            return text ?? string.Empty;
        }

        var builder = new StringBuilder(text.Length + 16);
        foreach (var ch in text)
        {
            builder.Append(ch switch
            {
                '&' => "&amp;",
                '<' => "&lt;",
                '>' => "&gt;",
                '"' => "&quot;",
                _ => null,
            } ?? ch.ToString());
        }

        return builder.ToString();
    }

    public static string Join(string? first, string? second) =>
        string.IsNullOrEmpty(first) ? second ?? string.Empty : string.IsNullOrEmpty(second) ? first : first + " " + second;

    /// <summary>
    /// A box's padding, its left and right sides also written as the inline start and end: Avalonia draws a control in a
    /// right-to-left flow mirrored, its whole box flipped across its width (<c>Visual.InvalidateMirrorTransform</c>,
    /// Avalonia 12.2.1 <c>src/Avalonia.Base/Visual.cs:840-861</c>, drawn with <c>new Matrix(-1, 0, 0, 1, width, 0)</c>,
    /// <c>src/Avalonia.Base/Rendering/ImmediateRenderer.cs:56</c>), so a <c>Padding</c>'s left side sits at its right, where
    /// CSS keeps a physical padding in place under <c>dir="rtl"</c>. The inline sides (CSS Logical Properties 1 §4.4) are the
    /// physical ones in a left-to-right flow and their mirror in a right-to-left one (LAYOUT-295). A text and an image bypass
    /// the mirror (<c>TextBlock.cs:394</c>, <c>Image.cs:90</c>), so their own padding stays physical. An even padding needs no
    /// inline sides.
    /// </summary>
    public static string Padding(global::Avalonia.Thickness padding) =>
        $"padding:{Px(padding.Top)} {Px(padding.Right)} {Px(padding.Bottom)} {Px(padding.Left)};"
        + (Math.Abs(padding.Left - padding.Right) < 0.001 ? string.Empty : $"padding-inline:{Px(padding.Left)} {Px(padding.Right)};");

    /// <summary>A box's margin, its left and right sides also written as the inline start and end, mirrored in a right-to-left flow as <see cref="Padding"/> is.</summary>
    public static string Margin(global::Avalonia.Thickness margin) => Margin(Px(margin.Top), Px(margin.Right), Px(margin.Bottom), Px(margin.Left));

    /// <summary>A control's margin from its sides as CSS lengths, overlapping a stack's children as its negative spacing does (<see cref="Panels.StackOverlaps.Margin"/>).</summary>
    public static string Margin(global::Avalonia.Controls.Control control, string top, string right, string bottom, string left) => Panels.StackOverlaps.Margin(control, top, right, bottom, left);

    /// <summary>
    /// A margin from its sides as CSS lengths, the left and right ones also as the inline start and end; on a control that
    /// flows otherwise than its parent, whose margin Avalonia lays out in the parent's space (<see cref="MirroredFlows"/>)
    /// where CSS maps its inline sides by its own direction, the right one first.
    /// </summary>
    public static string Margin(string top, string right, string bottom, string left, bool turned = false) =>
        $"margin:{top} {right} {bottom} {left};" + (string.Equals(left, right, StringComparison.Ordinal) ? string.Empty : turned ? $"margin-inline:{right} {left};" : $"margin-inline:{left} {right};");
}
