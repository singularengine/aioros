using System.Collections.Immutable;
using System.Globalization;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>Where a case sits in its page's XAML: its frame's first and last lines and its control's place.</summary>
internal sealed record CaseSpan(ConformanceCase Case, int Index, int First, int Last, string Frame, string Subject)
{
    public bool Holds(string place) => int.Parse(place.AsSpan(0, place.IndexOf(',')), CultureInfo.InvariantCulture) is var line && line >= First && line <= Last;
}

/// <summary>One way a case's web render differs from its desktop render: the element, what differs, and the two values.</summary>
internal sealed record Divergence(string Element, string Path, string Desktop, string Web)
{
    public override string ToString() => $"{Element} {Path}: desktop {Desktop}, web {Web}";
}

/// <summary>
/// The tolerances of the comparison, each from a difference the two renders make by design rather than by mistake.
/// </summary>
internal static class Tolerances
{
    /// <summary>
    /// An edge of a box, in pixels. Avalonia rounds every arranged box to whole device pixels (<c>UseLayoutRounding</c>,
    /// <c>Layoutable.ArrangeCore</c> and <c>LayoutHelper.RoundLayoutValue</c>), within half a pixel of the exact edge, and
    /// it rounds every desired size up to a whole pixel (<c>LayoutHelper.RoundLayoutSizeUp</c> in
    /// <c>Layoutable.MeasureCore</c>), so a box that shrinks to a text is up to a pixel wider than the text it holds; the
    /// browser keeps fractions, so the two renders of one layout are within two pixels (the parity page's width rounding).
    /// </summary>
    public const double Edge = 2.0;

    /// <summary>
    /// A text's extent along its line, as a share of its width, on top of <see cref="Edge"/>. Both renders draw Inter from
    /// the same font files, but Skia positions glyphs at the advances HarfBuzz gives in font units while Blink accumulates
    /// them at subpixel offsets, so a line's width differs by a fraction of a pixel per few dozen glyphs (measured: 0.1 px
    /// on a 292 px line).
    /// </summary>
    public const double TextShare = 0.005;

    /// <summary>
    /// The width a wrapped text's box may differ by along its line: the browser's range of a text wrapped at a space keeps
    /// the space at the end of the line it breaks (CSS Text 3, <c>white-space</c> hanging), Avalonia's line drops it, and a
    /// space of Inter at the matrix's sizes is under five pixels.
    /// </summary>
    public const double WrappedSpace = 5;

    /// <summary>The height above which a text holds more than one line at the matrix's 14 px text (a line is 17 px).</summary>
    public const double OneLine = 24;

    /// <summary>
    /// A color channel at a key point, as the compatibility bench compares non-glyph pixels (<c>PIXEL_TOLERANCE</c>): both
    /// draw sRGB, Skia and Blink blend translucent layers with different rounding.
    /// </summary>
    public const int Channel = 8;

    /// <summary>How far from any text a color is sampled, so antialiased glyph edges never count (<c>GLYPH_SHIFT</c>).</summary>
    public const double AwayFromText = 2;

    /// <summary>A visible sliver of a text, in pixels, that one render may clip away and the other keep: as wide as <see cref="Edge"/> at a clip edge.</summary>
    public const double Sliver = Edge;

    /// <summary>How far inside an element's visible box an edge point is sampled, past a 1 px border and its antialiased edge.</summary>
    public const double Inset = 3;
}

/// <summary>
/// The element-level comparison of a case: every element its XAML declares, found by its place on both targets and taken
/// relative to the case's frame, compared by box, visible box, visibility and text lines; every text by its box; and the
/// control's color at its center and inside its left and top edges. A popup is compared by what it shows: Avalonia draws
/// its child in an overlay and never the popup itself, where the web's popover element carries the popup's place.
/// </summary>
internal static class Comparison
{
    public static ImmutableArray<Divergence> Compare(CaseSpan span, MeasuredPage desktop, MeasuredPage web)
    {
        ArgumentNullException.ThrowIfNull(span);
        ArgumentNullException.ThrowIfNull(desktop);
        ArgumentNullException.ThrowIfNull(web);
        var mine = desktop.Elements.Where(e => span.Holds(e.Place)).ToImmutableArray();
        var theirs = web.Elements.Where(e => span.Holds(e.Place)).ToImmutableArray();
        if (mine.FirstOrDefault(e => e.Place == span.Frame) is not { } deskFrame || theirs.FirstOrDefault(e => e.Place == span.Frame) is not { } webFrame)
        {
            return [new Divergence("frame", "element", span.Frame, "not found")];
        }

        var frames = new Frames(deskFrame.Box, webFrame.Box, mine.GroupBy(static e => e.Place).ToImmutableDictionary(static g => g.Key, static g => g.First().Type, StringComparer.Ordinal), span.Subject, span.First);
        var found = ImmutableArray.CreateBuilder<Divergence>();
        foreach (var group in mine.GroupBy(static e => e.Place).Where(static group => group.First().Type != nameof(global::Avalonia.Controls.Primitives.Popup)))
        {
            found.AddRange(Elements(frames, group.Key, [.. group], [.. theirs.Where(e => e.Place == group.Key)]));
        }

        found.AddRange(theirs.Where(w => w.Shown && !frames.Types.ContainsKey(w.Place)).Select(extra => new Divergence("element" + Within(extra.Place, span.First), "element", "not shown", "shown " + extra.Box.From(webFrame.Box))));
        var deskTexts = Inside(desktop.Texts, deskFrame);
        var webTexts = Inside(web.Texts, webFrame);
        found.AddRange(TextDivergences(deskTexts, webTexts, [.. mine.Where(static e => e.Trimmed).Select(e => e.Visible.From(deskFrame.Box))]));
        var subjectMoved = found.Any(d => d.Element == frames.Name(span.Subject) && d.Path is "box" or "visible" or "element");
        if (!subjectMoved && mine.FirstOrDefault(e => e.Place == span.Subject) is { Shown: true } subject)
        {
            found.AddRange(Colors(subject.Visible, deskFrame.Box, webFrame.Box, desktop.Pixels, web.Pixels, [.. deskTexts.Concat(webTexts).Select(static t => t.Box)], frames.Types[span.Subject]));
        }

        return found.ToImmutable();
    }

    /// <summary>The two frames' boxes, the type of the control at each place, and how a place is named in a divergence.</summary>
    private sealed record Frames(Box Desktop, Box Web, ImmutableDictionary<string, string> Types, string Subject, int First)
    {
        /// <summary>The control at a place, named by its type, and by its line within the frame and its column when it is not the case's control.</summary>
        public string Name(string place) => (Types.GetValueOrDefault(place) ?? "element") + (place == Subject ? string.Empty : Within(place, First));
    }

    private static string Within(string place, int first) =>
        string.Create(CultureInfo.InvariantCulture, $"(+{int.Parse(place.AsSpan(0, place.IndexOf(',')), CultureInfo.InvariantCulture) - first},{place[(place.IndexOf(',') + 1)..]})");

    /// <summary>The elements at one place, in reading order on each side, compared pair by pair.</summary>
    private static IEnumerable<Divergence> Elements(Frames frames, string place, ImmutableArray<MeasuredElement> desktop, ImmutableArray<MeasuredElement> web)
    {
        var ours = desktop.OrderBy(static e => e.Box.Y).ThenBy(static e => e.Box.X).ToImmutableArray();
        var yours = web.OrderBy(static e => e.Box.Y).ThenBy(static e => e.Box.X).ToImmutableArray();
        var name = frames.Name(place);
        for (var i = 0; i < ours.Length; i++)
        {
            if (i >= yours.Length)
            {
                if (ours[i].Shown && place == frames.Subject)
                {
                    yield return new Divergence(name, "element", "shown " + ours[i].Box.From(frames.Desktop), "not marked");
                }
            }
            else
            {
                foreach (var divergence in Element(frames, name, ours[i], yours[i]))
                {
                    yield return divergence;
                }
            }
        }

        foreach (var extra in yours.Skip(ours.Length).Where(static w => w.Shown))
        {
            yield return new Divergence(name, "element", "not shown", "shown " + extra.Box.From(frames.Web));
        }
    }

    private static IEnumerable<Divergence> Element(Frames frames, string name, MeasuredElement d, MeasuredElement w)
    {
        if (d.Shown != w.Shown)
        {
            yield return new Divergence(name, "visible", Shown(d, frames.Desktop), Shown(w, frames.Web));
            yield break;
        }

        if (!d.Shown)
        {
            yield break;
        }

        var (db, wb) = (d.Box.From(frames.Desktop), w.Box.From(frames.Web));
        var (dv, wv) = (d.Visible.From(frames.Desktop), w.Visible.From(frames.Web));
        if (Differs(db, wb, 0))
        {
            yield return new Divergence(name, "box", db.ToString(), wb.ToString());
        }
        else if (Differs(dv, wv, 0))
        {
            yield return new Divergence(name, "clip", dv.ToString(), wv.ToString());
        }

        if (d.Lines > 0 && d.Lines != Math.Max(1, w.Lines))
        {
            yield return new Divergence(name, "text.lines", d.Lines.ToString(CultureInfo.InvariantCulture), w.Lines.ToString(CultureInfo.InvariantCulture));
        }

        if (d.Lines > 0 && d.Trimmed != w.Trimmed)
        {
            yield return new Divergence(name, "text.trimmed", d.Trimmed ? "trimmed" : "whole", w.Trimmed ? "trimmed" : "whole");
        }
    }

    private static IEnumerable<Divergence> TextDivergences(ImmutableArray<MeasuredText> desktop, ImmutableArray<MeasuredText> web, ImmutableArray<Box> trimmed)
    {
        foreach (var (text, match) in Texts(desktop, web))
        {
            var name = $"text \"{Short(text.Text)}\"";
            if (match is not { } other)
            {
                if (text.Box.Width > Tolerances.Sliver && text.Box.Height > Tolerances.Sliver)
                {
                    yield return new Divergence(name, "text.missing", text.Box.ToString(), "not shown");
                }

                continue;
            }

            var cut = trimmed.Any(t => t.Contains(text.Box.X + (text.Box.Width / 2), text.Box.Y + (text.Box.Height / 2), 0));
            if (Differs(text.Box, other.Box, cut ? double.PositiveInfinity : (Tolerances.TextShare * text.Box.Width) + (text.Box.Height > Tolerances.OneLine ? Tolerances.WrappedSpace : 0)))
            {
                yield return new Divergence(name, "text.box", text.Box.ToString(), other.Box.ToString());
            }
        }
    }

    private static string Shown(MeasuredElement e, Box frame) => e.Shown ? "shown " + e.Visible.From(frame) : "hidden";

    private static bool Differs(Box a, Box b, double textAllowance) =>
        Math.Abs(a.X - b.X) > Tolerances.Edge || Math.Abs(a.Y - b.Y) > Tolerances.Edge
        || Math.Abs(a.Right - b.Right) > Tolerances.Edge + textAllowance || Math.Abs(a.Bottom - b.Bottom) > Tolerances.Edge;

    private static ImmutableArray<MeasuredText> Inside(ImmutableArray<MeasuredText> texts, MeasuredElement frame) =>
        [.. texts.Where(t => frame.Box.Contains(t.Box.X + (t.Box.Width / 2), t.Box.Y + (t.Box.Height / 2), 0)).Select(t => t with { Text = Normalized(t.Text), Box = t.Box.From(frame.Box) })];

    private static string Normalized(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string Short(string text) => text.Length <= 24 ? text : text[..21] + "...";

    /// <summary>Each desktop text with the web's text of the same words nearest to it, each web text taken once.</summary>
    private static IEnumerable<(MeasuredText Text, MeasuredText? Match)> Texts(ImmutableArray<MeasuredText> ours, ImmutableArray<MeasuredText> theirs)
    {
        var taken = new HashSet<int>();
        foreach (var text in ours)
        {
            var best = theirs.Select((t, at) => (t, at)).Where(p => !taken.Contains(p.at) && Same(p.t.Text, text.Text))
                .OrderBy(p => Math.Abs(p.t.Box.X - text.Box.X) + Math.Abs(p.t.Box.Y - text.Box.Y)).Select(static p => (int?)p.at).FirstOrDefault();
            if (best is { } at)
            {
                taken.Add(at);
                yield return (text, theirs[at]);
            }
            else
            {
                yield return (text, null);
            }
        }
    }

    private static bool Same(string web, string desktop) => web == desktop || (web.EndsWith('…') && desktop.StartsWith(web[..^1], StringComparison.Ordinal));

    private static IEnumerable<Divergence> Colors(Box visible, Box deskFrame, Box webFrame, Pixels desktop, Pixels web, ImmutableArray<Box> texts, string type)
    {
        var box = visible.From(deskFrame);
        if (box.Width < 2 * (Tolerances.Inset + 1) || box.Height < 2 * (Tolerances.Inset + 1))
        {
            yield break;
        }

        var (cx, cy) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));
        foreach (var (name, x, y) in new[] { ("center", cx, cy), ("left", box.X + Tolerances.Inset, cy), ("top", cx, box.Y + Tolerances.Inset) })
        {
            if (texts.Any(t => t.Contains(x, y, Tolerances.AwayFromText)))
            {
                continue;
            }

            var (px, py) = ((int)Math.Floor(deskFrame.X + x), (int)Math.Floor(deskFrame.Y + y));
            var mine = desktop.At(px, py);
            var yours = web.At((int)Math.Floor(webFrame.X + x), (int)Math.Floor(webFrame.Y + y));
            if (mine is { } a && yours is { } b && !Near(desktop, px, py, b))
            {
                yield return new Divergence(type, "color." + name, Hex(a), Hex(b));
            }
        }
    }

    /// <summary>
    /// Whether the web's color at a key point is within <see cref="Tolerances.Channel"/> of the range the desktop's pixels
    /// span a pixel around it, per channel: where the point falls on an antialiased edge of a drawing, Skia's scan converter
    /// and Blink's give that pixel different coverage, and a drawing's edge may be a pixel off either way, as a box's is.
    /// </summary>
    private static bool Near(Pixels desktop, int x, int y, (byte R, byte G, byte B) web)
    {
        var around = Enumerable.Range(-1, 3).SelectMany(dy => Enumerable.Range(-1, 3).Select(dx => desktop.At(x + dx, y + dy))).OfType<(byte R, byte G, byte B)>().ToArray();
        static bool Within(IEnumerable<byte> values, byte value) => value >= values.Min() - Tolerances.Channel && value <= values.Max() + Tolerances.Channel;
        return Within(around.Select(static c => c.R), web.R) && Within(around.Select(static c => c.G), web.G) && Within(around.Select(static c => c.B), web.B);
    }

    private static string Hex((byte R, byte G, byte B) color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";
}
