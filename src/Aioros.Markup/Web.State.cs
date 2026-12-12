using Avalonia;
using Avalonia.Controls;

namespace Aioros.Markup;

/// <summary>The hints of the state that travels across a page's posts on the web: a library control's own, and the page's view model's.</summary>
public sealed partial class Web
{
    /// <summary>
    /// Set by a library on a control of its own, usually in its theme: the names of the control's own properties, comma
    /// separated, that hold where its visitor is in it (Aioros.Cosmo's questionnaire's <c>CurrentIndex</c>). The web writes
    /// each value in a hidden input and restores it before the next post is bound and its button looked for, as a tab
    /// control's selected index travels (decided with the user on 2026-10-19); an <c>int</c>, a <c>double</c>, a
    /// <c>bool</c> (or <c>bool?</c>), an enum or a <c>string</c>, in its invariant text. The native targets keep the
    /// control itself, so they ignore it. A page's own state, held by its view model, is kept with
    /// <see cref="KeepProperty"/>: naming in an app's XAML an attached property of the app, or a property the element or
    /// its style binds to the view model, is the build error <c>AIOROS040</c>.
    /// </summary>
    public static readonly AttachedProperty<string?> StateProperty =
        AvaloniaProperty.RegisterAttached<Web, Control, string?>("State");

    /// <summary>
    /// Set on a page's or a layout's element: the members of its data context, comma separated and dotted for a member of
    /// a member (<c>IsSheetOpen, Filter, Paging.Page</c>), whose values the web keeps across posts. The build resolves each
    /// against the element's <c>x:DataType</c> and fails on a member that does not exist, cannot be set or has a type the
    /// web cannot keep. Each post writes the members whose values differ from those its loaders give a model created anew,
    /// sealed with the app's Data Protection, and the next post restores them into the model before its fields are bound
    /// and its command runs, as Livewire keeps a component's properties and Blazor its <c>[PersistentState]</c>. The view
    /// model stays plain C#. The native targets keep the model in memory, so they ignore it.
    /// </summary>
    /// <remarks>
    /// List UI state only: what is open, selected or checked, the page of a list. A kept value comes back from the
    /// visitor's browser: sealed, so it is a value this server wrote, for this path and this visitor, within
    /// <c>SsrOptions.KeptStateLifetime</c>, but possibly an old one, restored over what the loaders just produced.
    /// Restoring it runs the member's setter and its <c>On…Changed</c> hooks before any command, on every post. Check a
    /// kept id against the current user and data in the command, and in any setter or hook that loads by it, as you
    /// check a posted field; never keep a flag or a value that grants anything.
    /// </remarks>
    public static readonly AttachedProperty<string?> KeepProperty =
        AvaloniaProperty.RegisterAttached<Web, Control, string?>("Keep");

    /// <summary>Gets <see cref="StateProperty"/>.</summary>
    /// <param name="control">The library's control.</param>
    /// <returns>The names of its properties that travel across posts.</returns>
    public static string? GetState(Control control) => control.GetValue(StateProperty);

    /// <summary>Sets <see cref="StateProperty"/>.</summary>
    /// <param name="control">The library's control.</param>
    /// <param name="value">The names of its properties that travel across posts, comma separated.</param>
    public static void SetState(Control control, string? value) => control.SetValue(StateProperty, value);

    /// <summary>Gets <see cref="KeepProperty"/>.</summary>
    /// <param name="control">The page's or layout's element.</param>
    /// <returns>The members of its data context the web keeps across posts.</returns>
    public static string? GetKeep(Control control) => control.GetValue(KeepProperty);

    /// <summary>Sets <see cref="KeepProperty"/>.</summary>
    /// <param name="control">The page's or layout's element.</param>
    /// <param name="value">The members of its data context the web keeps across posts, comma separated.</param>
    public static void SetKeep(Control control, string? value) => control.SetValue(KeepProperty, value);
}
