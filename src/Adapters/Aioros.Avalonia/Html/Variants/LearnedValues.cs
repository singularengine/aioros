using System.Collections.Immutable;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Variants;

/// <summary>
/// Bound values no slot can write, learned per value as Avalonia renders each, and each render picks the case of its value
/// (<see cref="LearnedNode"/>): a geometry bound through a converter (Ursa's demo turns each menu item's name into a
/// <c>StreamGeometry</c>; no public API gives a geometry's figures and a geometry is thread-affine), written for each value
/// of the binding's source the compiled page holds with the geometry Avalonia's binding gave the control that shows it; an
/// image's source that is not a bitmap bound the same way (a dish's name turned into a <c>DrawingImage</c> or a crop into a
/// <c>CroppedBitmap</c>), written with the image Avalonia's binding gave each control (<see cref="Vectors.ImageSources"/>); and
/// a brush a converter keeps for its value, which only the thread that made it can read (<see cref="Kept"/>), written the
/// same way; a bound <c>ThemeVariant</c> (a <c>ThemeVariantScope</c>'s), written for each variant the app declares; through a
/// converter from a value that is not a <c>bool</c> or an enum (Docket's theme name), each render picks the body of the
/// variant the converter gives for the model's value, which the plan runs as Avalonia's binding does. A kept brush's
/// source reads a value the page did not hold as the learned value whose brush is the same (<see cref="Runtime.Slots.KeptConversions"/>).
/// A source read through a scope that is gone (a detail whose <c>DataContext</c> is a selection the visitor cleared) is
/// learned too, with the property's default, as Avalonia's binding leaves it when its source path breaks (ENGINE-978).
/// </summary>
internal static class LearnedValues
{
    /// <summary>Whether the property is a geometry bound through a converter, a bound theme variant or a brush a converter keeps, which the plan learns per value.</summary>
    public static bool Learns(AvaloniaObject control, AvaloniaProperty property) =>
        LocalBindings.Of(control, property) is { } binding
        && ((typeof(Geometry).IsAssignableFrom(property.PropertyType) || Drawn(control, property) ? BindingFormats.Converter(binding) is not null : property.PropertyType == typeof(ThemeVariant)) || Kept(control, property, binding));

    /// <summary>
    /// Whether the property is a brush its binding's converter keeps for the value (Chorus's static table of section
    /// colors): the converter gives the very same brush again for the value, a brush made on the thread that first asked for
    /// it, which no other thread can read, so a plan writing a request could not; a converter that makes a brush per call
    /// is run by the plan instead (RANGES-171).
    /// </summary>
    private static bool Kept(AvaloniaObject control, AvaloniaProperty property, BindingExpressionBase binding) =>
        typeof(IBrush).IsAssignableFrom(property.PropertyType) && BindingFormats.Converter(binding) is { } converter
        && control is StyledElement { DataContext: { } scope } && binding is IDescription { Description: { } path } && path.All(static letter => char.IsLetterOrDigit(letter) || letter is '.' or '_')
        && PropertyPaths.Getter(path)(scope) is var value && Again(converter, value, BindingFormats.Parameter(binding), property.PropertyType) is AvaloniaObject kept
        && ReferenceEquals(Again(converter, value, BindingFormats.Parameter(binding), property.PropertyType), kept);

    private static object? Again(global::Avalonia.Data.Converters.IValueConverter converter, object? value, object? parameter, Type target)
    {
        try
        {
            return converter.Convert(value, target, parameter, System.Globalization.CultureInfo.CurrentCulture);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>Whether the property is an image's source that is not a bitmap (a drawing, a cropped bitmap), which only Avalonia's objects describe.</summary>
    private static bool Drawn(AvaloniaObject control, AvaloniaProperty property) =>
        property == Image.SourceProperty && control.GetValue(property) is IImage and not global::Avalonia.Media.Imaging.Bitmap;

    public static AvaloniaProperty? Next(Control control, HashSet<(Control, AvaloniaProperty)> expanding) =>
        AvaloniaPropertyRegistry.Instance.GetRegistered(control).FirstOrDefault(property => !expanding.Contains((control, property)) && Learns(control, property));

    public static void WriteVariants(PlanRecorder plan, Control control, AvaloniaProperty property, HashSet<(Control, AvaloniaProperty)> expanding, Action write)
    {
        expanding.Add((control, property));
        try
        {
            var converted = property.PropertyType == typeof(ThemeVariant) && BindingFormats.Converter(LocalBindings.Of(control, property)!) is not null;
            if ((converted ? plan.RawBoundPath(control, property) : plan.BoundPath(control, property)) is not { } path || path.StartsWith('^'))
            {
                plan.Fail($"{control.GetType().Name}.{property.Name} is bound through a converter to a value outside the item's scope, which the plan cannot learn");
                return;
            }

            var source = SlotSpec.Bound(path);
            var cases = converted ? Converted(control, property, path) : property.PropertyType == typeof(ThemeVariant) ? Variants() : Values(control, property, path);
            if (cases is null && converted && BoundConverters.Spec(LocalBindings.Of(control, property)!, path, typeof(ThemeVariant)) is { } variant)
            {
                (cases, source) = (Variants(), variant);
            }

            if (cases is null)
            {
                plan.Fail($"{control.GetType().Name}.{property.Name} is bound through a converter from a value that is not a bool or an enum, whose values the plan cannot list, and the plans file cannot rebuild its converter");
                return;
            }

            var keys = ImmutableArray.CreateBuilder<string>();
            var bodies = ImmutableArray.CreateBuilder<ImmutableArray<IPlanNode>>();
            using (plan.Learning(control, property))
            {
                foreach (var (key, value) in cases)
                {
                    using (LocalBindings.Override(control, property, value))
                    {
                        Settled.Rebuilt(control);
                        plan.Begin(plan.Scope);
                        write();
                        keys.Add(key);
                        bodies.Add(plan.End());
                    }
                }
            }

            Settled.Rebuilt(control);
            if (!converted && Kept(control, property, LocalBindings.Of(control, property)!) && BoundConverters.Spec(LocalBindings.Of(control, property)!, path, property.PropertyType) is { } convert
                && Runtime.Slots.KeptConversions.Spec(convert, keys) is { } kept)
            {
                source = kept;
            }

            plan.Add(new LearnedNode(Slots.Getter(source), keys.ToImmutable(), bodies.ToImmutable()) { Source = source });
        }
        finally
        {
            expanding.Remove((control, property));
        }
    }

    /// <summary>
    /// The variants a converter gives for every value its source can hold, a <c>bool</c> (and null for a nullable one) or
    /// every value of an enum, each keyed by the source's value (a page's light switch bound through a bool-to-variant
    /// converter); nothing for any other source.
    /// </summary>
    private static List<(string Key, object? Value)>? Converted(Control control, AvaloniaProperty property, string path)
    {
        var binding = LocalBindings.Of(control, property)!;
        var converter = BindingFormats.Converter(binding)!;
        var parameter = BindingFormats.Parameter(binding);
        object?[]? domain = PropertyPaths.Getter(path)(control.DataContext) switch
        {
            bool => [false, true, null],
            Enum value => [.. Enum.GetValues(value.GetType()).Cast<object?>()],
            _ => null,
        };
        return domain?.SelectMany(value => Convert(converter, value, parameter) is var (converted, variant) && converted ? [(LearnedNode.KeyOf(value), variant)] : Array.Empty<(string, object?)>()).ToList();
    }

    /// <summary>The variant the converter gives for a value, or nothing when it throws for it (a value the model never holds, such as null for a <c>bool</c>).</summary>
    private static (bool Converted, object? Variant) Convert(global::Avalonia.Data.Converters.IValueConverter converter, object? value, object? parameter)
    {
        try
        {
            return (true, converter.Convert(value, typeof(ThemeVariant), parameter, System.Globalization.CultureInfo.CurrentCulture) as ThemeVariant);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return (false, null);
        }
    }

    /// <summary>
    /// The variants the app can show: none, Avalonia's own, and every variant a theme dictionary of the application's
    /// resources and styles is keyed by (Semi's <c>Aquatic</c>, <c>Desert</c>...).
    /// </summary>
    private static List<(string Key, object? Value)> Variants()
    {
        var variants = new List<ThemeVariant?> { null, ThemeVariant.Default, ThemeVariant.Light, ThemeVariant.Dark };
        if (Application.Current is { } application)
        {
            Collect(application.Resources, variants);
            foreach (var style in application.Styles)
            {
                Collect(style, variants);
            }
        }

        return [.. variants.Distinct().Select(variant => (LearnedNode.KeyOf(variant), (object?)variant))];
    }

    private static void Collect(object? node, List<ThemeVariant?> variants)
    {
        switch (node)
        {
            case IResourceDictionary dictionary:
                variants.AddRange(dictionary.ThemeDictionaries.Keys);
                foreach (var merged in dictionary.MergedDictionaries)
                {
                    Collect(merged, variants);
                }

                break;
            case Styles styles:
                Collect(styles.Resources, variants);
                foreach (var style in styles)
                {
                    Collect(style, variants);
                }

                break;
            case StyleBase style:
                Collect(style.Resources, variants);
                foreach (var child in style.Children)
                {
                    Collect(child, variants);
                }

                break;
        }
    }

    /// <summary>
    /// The distinct values of the binding's source among the page's controls of the same type that bind the property the same
    /// way (the same path and converter), each with the value Avalonia's binding gave that control.
    /// </summary>
    private static List<(string Key, object? Value)> Values(Control control, AvaloniaProperty property, string path)
    {
        var binding = LocalBindings.Of(control, property)!;
        var converter = BindingFormats.Converter(binding)!.GetType();
        var description = (binding as IDescription)?.Description;
        var read = PropertyPaths.Getter(path);
        var found = new List<(string Key, object? Value)>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var root = (Visual?)TopLevel.GetTopLevel(control) ?? control;
        var controls = root.GetVisualDescendants().OfType<Control>().Prepend(control).ToList();
        foreach (var instance in controls.Where(candidate => candidate.GetType() == control.GetType()))
        {
            if (LocalBindings.Of(instance, property) is { } other && BindingFormats.Converter(other)?.GetType() == converter
                && (other as IDescription)?.Description == description && LearnedNode.KeyOf(read(instance.DataContext)) is var key && keys.Add(key))
            {
                found.Add((key, instance.GetValue(property)));
            }
        }

        if (Kept(control, property, binding))
        {
            found.AddRange(Shared(controls, binding, description, read, keys, property.PropertyType));
        }

        if (keys.Add(LearnedNode.KeyOf(null)))
        {
            found.Add((LearnedNode.KeyOf(null), null));
        }

        return found;
    }

    /// <summary>
    /// The values a kept brush's converter gives for the values of its source that other controls of the page bind through
    /// the very same converter, whatever their type and property (Cellar's selected wine's label and the list's dots, both
    /// colored by <c>WineStyle.Brush</c> from the wine's style), each converted as Avalonia's binding converts it.
    /// </summary>
    private static IEnumerable<(string Key, object? Value)> Shared(List<Control> controls, BindingExpressionBase binding, string? description, ValueGetter read, HashSet<string> keys, Type target)
    {
        var converter = BindingFormats.Converter(binding)!;
        var parameter = BindingFormats.Parameter(binding);
        foreach (var instance in controls)
        {
            foreach (var property in AvaloniaPropertyRegistry.Instance.GetRegistered(instance).Where(static property => typeof(IBrush).IsAssignableFrom(property.PropertyType)))
            {
                if (LocalBindings.Of(instance, property) is { } other && ReferenceEquals(BindingFormats.Converter(other), converter) && Equals(BindingFormats.Parameter(other), parameter)
                    && (other as IDescription)?.Description == description && read(instance.DataContext) is var value && keys.Add(LearnedNode.KeyOf(value))
                    && Again(converter, value, parameter, target) is AvaloniaObject kept)
                {
                    yield return (LearnedNode.KeyOf(value), kept);
                }
            }
        }
    }
}
