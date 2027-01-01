using Aioros.Avalonia.Html.Looks;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html;

/// <summary>
/// The box values bound to the model that every control's element carries, whatever its writer: a writer that opens
/// its element with <see cref="HtmlContext.Root"/> writes them itself; for any other, they are written into the inline
/// style of the first element it opens, before it writes a control of its own inside, so no writer can drop them.
/// </summary>
internal sealed class BoxValues
{
    private readonly Stack<Writing> _open = new();

    /// <summary>
    /// The bound values the writer writes in the control's inline style: none when they were placed in its first element
    /// already; otherwise the writer writes the control's style itself, choosing which values go where (a field's effects on
    /// the wrapper that holds its messages), so none is placed again.
    /// </summary>
    public List<InlineSlot> Carry(Control control, List<InlineSlot> slots)
    {
        if (Find(control) is not { } writing)
        {
            return slots;
        }

        if (writing.Placed)
        {
            return [];
        }

        writing.Written = true;
        return slots;
    }

    /// <summary>Notes values the writer wrote in its own element's style apart from its box (a shape's place in its canvas), so they are not placed again.</summary>
    public List<InlineSlot> Wrote(Control control, List<InlineSlot> slots)
    {
        Find(control)?.Elsewhere.AddRange(slots.Select(static slot => slot.Name));
        return slots;
    }

    public void Open(HtmlContext context, Control control) => _open.Push(new Writing(control, context.Plan.Place()));

    /// <summary>
    /// Places the values of the control being written before a control inside it is written in the same scope; a control
    /// written into a scope of its own (an item's body the plan repeats) leaves them for what the writer writes after.
    /// </summary>
    public void Settle(HtmlContext context)
    {
        if (_open.TryPeek(out var top) && top.Mark.Depth == context.Plan.Place().Depth)
        {
            Place(context, top);
        }
    }

    public void Close(HtmlContext context) => Place(context, _open.Pop());

    private Writing? Find(Control control) => _open.FirstOrDefault(writing => ReferenceEquals(writing.Control, control));

    private static void Place(HtmlContext context, Writing writing)
    {
        if (writing.Settled)
        {
            return;
        }

        writing.Settled = true;
        if (!writing.Written && BoundStyles.Box(writing.Control).Where(slot => !writing.Elsewhere.Contains(slot.Name)).ToList() is { Count: > 0 } slots)
        {
            writing.Placed = context.Plan.StyleFirst(writing.Mark, () => BoundStyles.Write(context, writing.Control, slots));
        }
    }

    private sealed class Writing(Control control, (int Depth, int Count, int Offset) mark)
    {
        public Control Control { get; } = control;

        public (int Depth, int Count, int Offset) Mark { get; } = mark;

        public bool Settled { get; set; }

        public bool Written { get; set; }

        public bool Placed { get; set; }

        public List<string> Elsewhere { get; } = [];
    }
}
