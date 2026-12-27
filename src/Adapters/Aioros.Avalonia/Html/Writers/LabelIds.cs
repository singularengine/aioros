using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// The ids a prompt gives the texts other elements name (its title and description). A text a presenter builds for
/// its content is named by its presenter, since a rebuild of the presenter, as a plan's trace of another value does,
/// replaces the text with another that shows the same content.
/// </summary>
internal sealed class LabelIds
{
    private readonly Dictionary<Control, string> _texts = [];
    private readonly Dictionary<ContentPresenter, string> _presented = [];
    private readonly Dictionary<Control, string> _labels = [];
    private readonly Dictionary<Control, string> _labelled = [];

    public int Count => _texts.Count + _presented.Count;

    public void Name(Control text, string id)
    {
        if ((text as ContentPresenter ?? Presenter(text)) is { } presenter)
        {
            _presented[presenter] = id;
        }
        else
        {
            _texts[text] = id;
        }
    }

    /// <summary>Names a label and the target it labels, which the target's <c>aria-labelledby</c> names.</summary>
    public void Label(Control label, Control target, string id)
    {
        _labels[label] = id;
        _labelled.TryAdd(target, id);
    }

    /// <summary>The id of a label that targets a control.</summary>
    public string? LabelId(Control label) => _labels.GetValueOrDefault(label);

    /// <summary>The <c>aria-labelledby</c> naming <paramref name="target"/> by the first label that targets it, if one does.</summary>
    public string LabelledBy(Control target) => _labelled.TryGetValue(target, out var label) ? $" aria-labelledby=\"{label}\"" : string.Empty;

    /// <summary>The id of a text, a presenter's text by its presenter; a presenter itself is named only by the text it builds.</summary>
    public string? Of(Control control) =>
        Presenter(control) is { } presenter ? _presented.GetValueOrDefault(presenter) : _texts.GetValueOrDefault(control);

    /// <summary>The presenter that built a control for its content, which a rebuild builds again.</summary>
    public static ContentPresenter? Presenter(Control control) =>
        control.GetVisualParent() is ContentPresenter presenter && ReferenceEquals(presenter.Child, control) && presenter.Content is not Control ? presenter : null;
}
