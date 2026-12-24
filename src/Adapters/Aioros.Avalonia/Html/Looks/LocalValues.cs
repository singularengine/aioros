using Avalonia;
using Avalonia.Data;
using Avalonia.Diagnostics;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// The values set on a control's own, on its descendants and on their render transforms, kept to be put back. Avalonia
/// stops a style animation held at its end (<c>FillMode</c> <c>Forward</c> or <c>Both</c>) by setting its last value as
/// the target's own value, so a look written after a class that started one was toggled off would keep that value, which
/// a page compiled without the class never has (ENGINE-542).
/// </summary>
internal sealed class LocalValues
{
    private readonly List<(AvaloniaObject Owner, Dictionary<AvaloniaProperty, Kept> Values)> _owners;

    private LocalValues(List<(AvaloniaObject, Dictionary<AvaloniaProperty, Kept>)> owners) => _owners = owners;

    public static LocalValues Of(Visual visual) => new([.. Owners(visual).Select(static owner => (owner, Read(owner)))]);

    /// <summary>
    /// Clears every value set on an object since it was read and puts back each one it had then; a value an animation
    /// played over then, whose own value Avalonia does not tell, is left as it is.
    /// </summary>
    public void Restore()
    {
        foreach (var (owner, values) in _owners)
        {
            foreach (var (property, now) in Read(owner).Where(static value => value.Value.Own))
            {
                if (!values.TryGetValue(property, out var kept))
                {
                    owner.ClearValue(property);
                }
                else if (kept.Own && !Equals(kept.Value, now.Value))
                {
                    owner.SetValue(property, kept.Value);
                }
            }
        }
    }

    private static IEnumerable<AvaloniaObject> Owners(Visual visual) =>
        visual.GetVisualDescendants().Prepend(visual).SelectMany(static owner => Transforms(owner.RenderTransform).Prepend<AvaloniaObject>(owner));

    private static IEnumerable<AvaloniaObject> Transforms(ITransform? transform) => transform switch
    {
        TransformGroup group => group.Children.SelectMany(Transforms).Prepend(group),
        Transform single => [single],
        _ => [],
    };

    private static Dictionary<AvaloniaProperty, Kept> Read(AvaloniaObject owner)
    {
        var values = new Dictionary<AvaloniaProperty, Kept>();
        foreach (var property in AvaloniaPropertyRegistry.Instance.GetRegistered(owner).Where(property => !property.IsDirect && !property.IsReadOnly && owner.IsSet(property)))
        {
            var value = owner.GetDiagnostic(property);
            if (value.Priority is BindingPriority.LocalValue or BindingPriority.Animation)
            {
                values[property] = new Kept(value.Priority == BindingPriority.LocalValue, value.Value);
            }
        }

        return values;
    }

    private readonly record struct Kept(bool Own, object? Value);
}
