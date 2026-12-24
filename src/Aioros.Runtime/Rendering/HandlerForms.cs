using System.Collections.Immutable;

namespace Aioros.Runtime.Rendering;

/// <summary>The fields of the posts that run a page's own event handlers on the server.</summary>
public static class HandlerForms
{
    /// <summary>
    /// The field the framework's script posts for an event a page's code-behind handles (<c>token|kind|arguments</c>): the
    /// engine raises it on the control the token names, running the same handler it runs on the desktop, and answers.
    /// </summary>
    public const string EventField = "_evt";

    /// <summary>
    /// The sealed hidden field an answer to a handled event carries: what the page's code-behind changed on its controls
    /// (classes, local values), which the next post restores on its fresh page before anything else, as a library's
    /// travelling state is.
    /// </summary>
    public const string EffectsField = "_se";

    /// <summary>Whether a post runs a page's code-behind, or carries what it changed, which only the engine applies and writes.</summary>
    public static bool RunsCodeBehind(ImmutableDictionary<string, string> form)
    {
        ArgumentNullException.ThrowIfNull(form);
        return form.ContainsKey(EventField) || form.ContainsKey(EffectsField);
    }
}
