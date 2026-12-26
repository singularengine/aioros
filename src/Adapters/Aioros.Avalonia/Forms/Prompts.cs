using System.Collections.Immutable;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Html.Writers;
using Aioros.Markup;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// What a window showed before a post's commands ran, to tell what they left for the user: a prompt over the page (a
/// control added to a panel of the page that is not an items panel or a repeater, which realizes its items' elements anew
/// as its items are replaced (ENGINE-751), as an overlay dialog host adds its dialog and its mask), which a command still pending waits on, and the notices of the post's last step (a content control added to a
/// panel outside the page, as a window notification manager adds its cards to the adorner layer, and not a part of a
/// marked dialog, which the page writes in its own <c>&lt;dialog&gt;</c> wherever the library shows it). A part of the
/// page a command made visible, holding a button the visitor can press, is a prompt too, written where it sits: a view's
/// handler of a ReactiveUI <c>Interaction</c> shows such a panel and awaits its buttons.
/// </summary>
internal sealed class Prompts
{
    private readonly Window _window;
    private readonly HashSet<Visual> _before;
    private readonly HashSet<Visual> _shownBefore;
    private HashSet<Visual> _step;
    private HashSet<Visual> _shownInStep;
    private HashSet<Visual>? _noticesSince;
    private Task? _waiting;

    private Prompts(Window window)
    {
        _window = window;
        _before = [.. window.GetVisualDescendants()];
        _shownBefore = Shown(_before);
        (_step, _shownInStep) = (_before, _shownBefore);
    }

    /// <summary>The steps that opened the prompts shown, for their <c>_prompt</c> field.</summary>
    public string? Replay { get; set; }

    /// <summary>The step that showed this post's notices, which a button of a notice posts to be replayed before its own.</summary>
    public string? NoticeReplay { get; set; }

    /// <summary>The command waiting on the open prompts, which resumes once a step closes them.</summary>
    public Task? Running { get; set; }

    /// <summary>The name of the live page the open prompts stay on, for their <c>_live</c> field.</summary>
    public string? Live { get; set; }

    public static Prompts Watch(Window window) => new(window);

    /// <summary>Notes the command the post's press left running: what it revealed in the page is a prompt only while it waits.</summary>
    public void Waits(Task? command) => _waiting = command;

    /// <summary>Starts a step: the notices shown from now on are this step's.</summary>
    public void Step()
    {
        _step = [.. _window.GetVisualDescendants()];
        _shownInStep = Shown(_step);
    }

    /// <summary>Whether a prompt is open over the page or revealed in it.</summary>
    public bool Opened() => OpenPrompts(_before).Any() || Revealed(_before, _shownBefore, _waiting).Any();

    /// <summary>Whether a prompt opened in this step, whose pressed command is still running.</summary>
    public bool OpenedInStep(Task? pressed) => OpenPrompts(_step).Any() || Revealed(_step, _shownInStep, pressed).Any();

    /// <summary>Whether the post showed notices so far.</summary>
    public bool Noticed() => Notices(_before).Any();

    /// <summary>Runs a step that presses a button of a notice an earlier step showed: the notices written meanwhile are all of this post's, so its button is found.</summary>
    public async ValueTask<T> WithNoticesAsync<T>(Func<ValueTask<T>> step)
    {
        _noticesSince = _before;
        try
        {
            return await step();
        }
        finally
        {
            _noticesSince = null;
        }
    }

    /// <summary>The open prompts' controls, in the order they were added.</summary>
    public IEnumerable<Control> Open() => OpenPrompts(_before);

    /// <summary>Whether a control belongs to a prompt open now.</summary>
    public Func<Control, bool> Held()
    {
        var open = OpenPrompts(_before).Concat(Revealed(_before, _shownBefore, _waiting)).ToHashSet<Visual>();
        return control => control.GetSelfAndVisualAncestors().Any(open.Contains);
    }

    /// <summary>What the answer writes after the page: the open prompts by host, and this step's notices by the panel that shows them.</summary>
    public Overlays Shown()
    {
        var prompts = OpenPrompts(_before).GroupBy(control => (Panel)control.GetVisualParent()!)
            .Select(group => new PromptLayer(group.Key, [.. group]))
            .ToImmutableArray();
        var notices = Notices(_noticesSince ?? _step).GroupBy(control => (Panel)control.GetVisualParent()!)
            .Select(group => new NoticeLayer(group.Key, [.. group]))
            .ToImmutableArray();
        var revealed = Revealed(_before, _shownBefore, _waiting).ToImmutableArray();
        var open = !prompts.IsEmpty || !revealed.IsEmpty;
        return new Overlays(prompts, open ? Replay : null, notices) { NoticeReplay = notices.IsEmpty ? null : NoticeReplay, Live = open ? Live : null, Revealed = revealed };
    }

    private static HashSet<Visual> Shown(HashSet<Visual> visuals) => [.. visuals.Where(Visible)];

    /// <summary>Whether a visual is shown in its window, which the engine lays out without showing it (so Avalonia's <c>IsEffectivelyVisible</c> is false throughout).</summary>
    private static bool Visible(Visual visual) => visual.GetSelfAndVisualAncestors().TakeWhile(static part => part is not TopLevel).All(static part => part.IsVisible);

    /// <summary>
    /// The parts of the page shown since a moment that were there and hidden then, outermost only, each holding a button
    /// the visitor can press: what a command that awaits its answer revealed for it.
    /// </summary>
    private IEnumerable<Control> Revealed(HashSet<Visual> before, HashSet<Visual> shown, Task? waiting) =>
        waiting is { IsCompleted: false } && _window.Content is Visual page
            ? page.GetVisualDescendants().OfType<Control>().Where(control =>
                control.TemplatedParent is null && before.Contains(control) && Visible(control) && !shown.Contains(control) && control.GetVisualParent() is { } parent && shown.Contains(parent)
                && Answerable(control) && control.GetVisualDescendants().OfType<Button>().Any(static button => Visible(button) && button.IsEffectivelyEnabled))
            : [];

    /// <summary>Whether the pointer reaches the control, through it and its ancestors: what it does not reach, as a layer an animation draws on, the visitor cannot answer (ENGINE-578).</summary>
    private static bool Answerable(Control control) => control.GetSelfAndVisualAncestors().OfType<global::Avalonia.Input.InputElement>().All(static part => part.IsHitTestVisible);

    private IEnumerable<Control> OpenPrompts(HashSet<Visual> before) =>
        _window.Content is Visual page
            ? _window.GetVisualDescendants().OfType<Control>().Where(control =>
                !before.Contains(control) && control.GetVisualParent() is Panel { IsItemsHost: false, TemplatedParent: null } panel and not ItemsRepeater && _before.Contains(panel) && Answerable(control)
                && (ReferenceEquals(panel, page) || page.IsVisualAncestorOf(panel)))
            : [];

    private IEnumerable<Control> Notices(HashSet<Visual> since)
    {
        if (_window.Content is not Visual page)
        {
            return [];
        }

        var shown = _window.GetVisualDescendants().OfType<ContentControl>()
            .Where(control => !since.Contains(control) && control.GetVisualParent() is Panel { IsItemsHost: false } && !ReferenceEquals(control, page) && !page.IsVisualAncestorOf(control) && !Marked(control) && !PopupWriters.Hosts(control))
            .ToList();
        var set = shown.ToHashSet();
        return shown.Where(control => !control.GetVisualAncestors().Any(ancestor => ancestor is ContentControl outer && set.Contains(outer)));
    }

    /// <summary>Whether a control is a marked dialog's part or inside one (<c>a:Web.ModalOf</c>), which the page writes in its own <c>&lt;dialog&gt;</c>.</summary>
    private static bool Marked(Control control) =>
        control.GetSelfAndVisualAncestors().OfType<Control>().Any(static part => Web.GetModalOf(part) is not null);
}
