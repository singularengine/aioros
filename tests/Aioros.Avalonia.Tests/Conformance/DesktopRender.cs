using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Html;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Markup.Xaml.Diagnostics;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>A value a case expects the desktop to hold on the control at a place, as its XAML gives it.</summary>
internal sealed record ExpectedValue(string Place, string Property, string Value);

/// <summary>A page's desktop render: the body the web target writes for it, its compiled page, what Avalonia shows, and the expected values it does not hold.</summary>
internal sealed record DesktopPage(string Body, CompiledPage Page, MeasuredPage Measured, ImmutableArray<string> Unheld);

/// <summary>
/// A page of cases realized once in headless Avalonia: written as the web target writes it, with every control's element
/// marked with its place in the XAML (a design render, <see cref="DesignMarks"/>), at the desktop size the warm-up compiles
/// at; then shown at the case width, as the compatibility bench's capture shows a page, and read element by element.
/// </summary>
internal static class DesktopRender
{
    public static DesktopPage Read(XamlSources sources, string xaml, string source, object model, int width, int height, IReadOnlyList<ExpectedValue> expected) =>
        PageCaptures.With(clock => PageWindows.With(
            () => PageComposer.Compose([() => sources.Parse(xaml, source)], [model]),
            "light",
            (window, root) =>
            {
                var page = HtmlCompiler.Compile(window, root, [model], planning: false, design: true);
                var writer = new ArrayBufferWriter<byte>();
                page.Plan.RenderBody(writer, [model]);
                var capture = PageCaptures.Capture(window, new CaptureOptions("light", width, height), clock);
                var placed = window.GetVisualDescendants().OfType<Control>().Select(control => (Control: control, Place: Place(control))).Where(static c => c.Place is not null).ToImmutableArray();
                return new DesktopPage(
                    Encoding.UTF8.GetString(writer.WrittenSpan),
                    page,
                    new MeasuredPage([.. placed.Select(c => Measured(window, c.Control, c.Place!))], Texts(window), Decoded(capture.Png)),
                    [.. expected.Select(value => Unheld(placed, value)).OfType<string>()]);
            },
            clock.Attach));

    /// <summary>The pixels of a PNG, as either render gives them.</summary>
    public static Pixels Decoded(byte[] png)
    {
        using var stream = new MemoryStream(png);
        using var bitmap = new Bitmap(stream);
        var (width, height) = (bitmap.PixelSize.Width, bitmap.PixelSize.Height);
        var bytes = new byte[width * height * 4];
        var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, width, height), pinned.AddrOfPinnedObject(), bytes.Length, width * 4);
        }
        finally
        {
            pinned.Free();
        }

        if (bitmap.Format == PixelFormat.Rgba8888)
        {
            for (var at = 0; at < bytes.Length; at += 4)
            {
                (bytes[at], bytes[at + 2]) = (bytes[at + 2], bytes[at]);
            }
        }

        return new Pixels(width, height, bytes);
    }

    private static string? Place(Control control) =>
        XamlSourceInfo.GetXamlSourceInfo(control) is { SourceUri.IsFile: true } info ? string.Create(CultureInfo.InvariantCulture, $"{info.LineNumber},{info.LinePosition}") : null;

    private static string? Unheld(ImmutableArray<(Control Control, string? Place)> placed, ExpectedValue expected)
    {
        if (placed.FirstOrDefault(c => c.Place == expected.Place).Control is not { } control)
        {
            return $"{expected.Place} no control at {expected.Place}";
        }

        if (AvaloniaPropertyRegistry.Instance.FindRegistered(control, expected.Property) is not { } property)
        {
            return $"{expected.Place} {control.GetType().Name} has no {expected.Property}";
        }

        var held = control.GetValue(property);
        var wanted = ConformanceCase.Parse(property.PropertyType, expected.Value);
        return Equals(held, wanted) ? null : $"{expected.Place} {control.GetType().Name}.{expected.Property} is {held}, not {expected.Value}";
    }

    private static MeasuredElement Measured(Window window, Control control, string place)
    {
        var box = control.TransformToVisual(window) is { } transform ? Laid(new Rect(control.Bounds.Size).TransformToAABB(transform)) : Box.Empty;
        var visible = Clipped(window, control, box);
        var shown = control.IsEffectivelyVisible && control.GetSelfAndVisualAncestors().All(static visual => visual.Opacity > 0) && !visible.IsEmpty;
        var (lines, trimmed) = control is TextBlock { TextLayout: { } layout } ? (layout.TextLines.Count, layout.TextLines.Any(static line => line.HasCollapsed)) : (0, false);
        return new MeasuredElement(place, control.GetType().Name, box, shown ? visible : Box.Empty, shown, lines, trimmed);
    }

    /// <summary>What of a box in window pixels the visual's clipping ancestors leave visible: each one's bounds when it clips to them.</summary>
    private static Box Clipped(Window window, Visual visual, Box box, bool self = false)
    {
        foreach (var ancestor in self ? visual.GetSelfAndVisualAncestors() : visual.GetVisualAncestors())
        {
            if ((ancestor.ClipToBounds || ancestor.Clip is not null) && ancestor.TransformToVisual(window) is { } clip)
            {
                box = box.Intersect(Laid(new Rect(ancestor.Bounds.Size).TransformToAABB(clip)));
            }
        }

        return box;
    }

    /// <summary>The texts the window draws, each the bounds of its glyph lines as the compatibility bench reads them (<see cref="CapturedTexts"/>), cut to what its clipping ancestors leave visible.</summary>
    private static ImmutableArray<MeasuredText> Texts(Window window) =>
        [.. window.GetVisualDescendants().OfType<Control>().Where(static c => c.IsEffectivelyVisible && c.GetSelfAndVisualAncestors().All(static v => v.Opacity > 0)).Select(control => Text(window, control)).OfType<MeasuredText>()];

    private static MeasuredText? Text(Window window, Control control)
    {
        var (text, layout, origin) = control switch
        {
            AccessText access => (access.Text?.Replace("_", string.Empty, StringComparison.Ordinal), access.TextLayout, new Point(access.Padding.Left, access.Padding.Top)),
            TextBlock block => (block.Inlines is { Count: > 0 } inlines ? inlines.Text : block.Text, block.TextLayout, new Point(block.Padding.Left, block.Padding.Top)),
            TextPresenter presenter => (presenter.Text, presenter.TextLayout, default(Point)),
            _ => (null, null, default),
        };
        if (string.IsNullOrWhiteSpace(text) || layout is null || layout.TextLines.Count == 0 || control.TransformToVisual(window) is not { } transform)
        {
            return null;
        }

        var left = layout.TextLines.Min(static line => line.Start);
        var right = layout.TextLines.Max(static line => line.Start + line.Width);
        var bounds = Clipped(window, control, Laid(new Rect(origin.X + left, origin.Y, Math.Max(0, right - left), layout.Height).TransformToAABB(transform)), self: true);
        return bounds.IsEmpty ? null : new MeasuredText(text.Trim(), bounds);
    }

    private static Box Laid(Rect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);
}
