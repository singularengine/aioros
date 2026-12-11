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

    /// <summary>The id of a text, a presenter's text by its presenter; a presenter itself is named only by the text it builds.</summary>
    public string? Of(Control control) =>
        Presenter(control) is { } presenter ? _presented.GetValueOrDefault(presenter) : _texts.GetValueOrDefault(control);

    /// <summary>The presenter that built a control for its content, which a rebuild builds again.</summary>
    public static ContentPresenter? Presenter(Control control) =>
        control.GetVisualParent() is ContentPresenter presenter && ReferenceEquals(presenter.Child, control) && presenter.Content is not Control ? presenter : null;
}
