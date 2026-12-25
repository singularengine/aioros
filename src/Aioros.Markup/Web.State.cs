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
    /// the framework itself (<see cref="KeepProperty"/>): naming in an app's XAML an attached property of the app, or a property the element or
    /// its style binds to the view model, is the build error <c>AIOROS040</c>.
    /// </summary>
    public static readonly AttachedProperty<string?> StateProperty =
        AvaloniaProperty.RegisterAttached<Web, Control, string?>("State");

    /// <summary>
    /// Set on a page's or a layout's element: members of its data context, comma separated and dotted for a member of a
    /// member (<c>Filter, Paging.Page</c>), that the web carries across posts besides the state the build finds on its
    /// own. The web carries a page's view-model state without it (decision "The framework carries a page's view-model
    /// state"): every state member of the page's and its layouts' view models. List here what the build cannot tell is the
    /// model's own, such as a member of an object the model was given rather than created. The build resolves each against
    /// the element's <c>x:DataType</c> and fails on a member that does not exist, cannot be set or has a type the web cannot
    /// carry. The native targets keep the model in memory, so they ignore it.
    /// </summary>
    /// <remarks>
    /// A carried value comes back from the visitor's browser: sealed, so it is a value this server wrote, for this path and
    /// this visitor, within <c>SsrOptions.KeptStateLifetime</c>, but possibly an old one, restored over what the loaders just
    /// produced. It is restored into the member's storage, as the desktop's model simply still holds it: no setter and no
    /// <c>On…Changed</c> hook runs for it. Check a carried id against the current user and data in the command, as you
    /// check a posted field; name a member that grants anything in <see cref="ForgetProperty"/>.
    /// </remarks>
    public static readonly AttachedProperty<string?> KeepProperty =
        AvaloniaProperty.RegisterAttached<Web, Control, string?>("Keep");

    /// <summary>
    /// Set on a page's or a layout's element: members of its data context, comma separated and dotted for a member of a
    /// member (<c>Token, Board.Cache</c>), that the web does not carry across posts: each post builds them again, as a view
    /// model created anew has them (Livewire's <c>#[Locked]</c> and Blazor's opt-in persistence keep such members out the
    /// other way round). Name what the web need not or must not carry: a cache, a value each post recomputes, a large
    /// list the loaders give again, or a flag that grants anything. A member that does not exist is the build error
    /// <c>AIOROS041</c>. The native targets keep the model in memory, so they ignore it.
    /// </summary>
    public static readonly AttachedProperty<string?> ForgetProperty =
        AvaloniaProperty.RegisterAttached<Web, Control, string?>("Forget");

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

    /// <summary>Gets <see cref="ForgetProperty"/>.</summary>
    /// <param name="control">The page's or layout's element.</param>
    /// <returns>The members of its data context the web does not carry across posts.</returns>
    public static string? GetForget(Control control) => control.GetValue(ForgetProperty);

    /// <summary>Sets <see cref="ForgetProperty"/>.</summary>
    /// <param name="control">The page's or layout's element.</param>
    /// <param name="value">The members of its data context the web does not carry across posts, comma separated.</param>
    public static void SetForget(Control control, string? value) => control.SetValue(ForgetProperty, value);
}
