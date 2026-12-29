using Aioros.Avalonia.Html.Looks;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html;

/// <summary>What a write recorded, in order: a control's start or end, or a rule its look added to the page's sheet.</summary>
internal enum WriteEvent
{
    Start,
    End,
    Rule,
    StackBelow,
    StackGap,
    HideAbove,
    HideBelow,
    Dismiss,
}

/// <summary>
/// One entry of a <see cref="WriteLog"/>: a control's start or end with the top-level node the body had reached there
/// (<c>-1</c> inside a scope), the kind of parent it was written in and whether the writer's context was plain (no item,
/// stand-in, opener or browser flag frame around it); or a sheet rule, with its name and text or the widths it uses.
/// </summary>
internal readonly record struct WriteEntry(WriteEvent Kind, Control? Control = null, int Node = -1, ParentKind Parent = ParentKind.Single, bool Plain = false, string? Name = null, string? Css = null, double Width = 0, double Gap = 0)
{
    public WriteEntry Shifted(int by) => Kind is WriteEvent.Start or WriteEvent.End && Node >= 0 ? this with { Node = Node + by } : this;
}

/// <summary>
/// The record of one write of a page, kept with a page the engine keeps between development answers: where each control
/// starts and ends in the body, and every rule its looks used, in order, so a later answer can put a new element's body in
/// the place of an old one's and build the sheet a full write would (<see cref="Replay"/>).
/// </summary>
internal sealed class WriteLog
{
    public List<WriteEntry> Entries { get; } = [];

    /// <summary>How many controls the write started.</summary>
    public int Controls { get; private set; }

    public void Start(Control control, int node, ParentKind parent, bool plain)
    {
        Controls++;
        Entries.Add(new WriteEntry(WriteEvent.Start, control, node, parent, plain));
    }

    public void End(Control control, int node) => Entries.Add(new WriteEntry(WriteEvent.End, control, node));

    public void Add(WriteEntry entry) => Entries.Add(entry);

    /// <summary>A sheet whose rules are the logged ones, added in the order the log gives.</summary>
    public static StyleSheet Replay(IEnumerable<WriteEntry> entries)
    {
        var sheet = new StyleSheet();
        foreach (var entry in entries)
        {
            switch (entry.Kind)
            {
                case WriteEvent.Rule:
                    sheet.AddRule(entry.Name!, entry.Css!);
                    break;
                case WriteEvent.StackBelow:
                    sheet.StackBelow(entry.Width, entry.Plain);
                    break;
                case WriteEvent.StackGap:
                    sheet.StackGap(entry.Width, entry.Gap);
                    break;
                case WriteEvent.HideAbove:
                    sheet.HideAbove(entry.Width);
                    break;
                case WriteEvent.HideBelow:
                    sheet.HideBelow(entry.Width);
                    break;
                case WriteEvent.Dismiss:
                    sheet.Dismisses(entry.Name);
                    break;
            }
        }

        return sheet;
    }
}
