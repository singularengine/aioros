using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// Reports a style animation whose key frames set a brush property to gradient brushes (<c>Foreground</c> to a
/// <c>LinearGradientBrush</c>) on the controls of a type a style also sets that property on outside its key frames
/// (<c>AIOROS068</c>): Avalonia's brush animator turns the key frames into a gradient animation whose neutral value is the
/// control's value of the property, cast to a gradient brush, and that cast throws <c>InvalidCastException</c> when the
/// value is a solid brush, which a style's solid setter gives, and, for an inherited <c>Foreground</c>, the theme's solid
/// foreground the control inherits before any style's gradient applies. The rule holds for a style setter of the same
/// property in the same file or either of them in the app's styles (a file whose root is <c>Application</c> or
/// <c>Styles</c>), when one's type is the other's or derives from it as their selectors take it; a gradient the element
/// sets itself, inline or as a <c>{StaticResource}</c> of a gradient brush, is a local value the animation starts from: a
/// style whose elements all set it are not reported.
/// </summary>
internal static class GradientAnimations
{
    private static readonly string[] Scopes = ["Application", "Styles"];

    public static void Report(GeneratorOutput output, Compilation compilation, System.Collections.Immutable.ImmutableArray<(string Path, string Text)> files)
    {
        var styled = files.Where(file => file.Text.IndexOf("Style", StringComparison.Ordinal) >= 0)
            .Select(file => (file.Path, Root: StyleSelectors.Root(file.Text)))
            .Where(file => file.Root is not null)
            .Select(file => (file.Path, Root: file.Root!, Wide: Array.IndexOf(Scopes, file.Root!.Name.LocalName) >= 0))
            .ToList();
        var setters = styled.SelectMany(file => Setting(compilation, file.Root).Select(found => (file.Path, file.Wide, found.Style, found.Property, found.Solid, found.Matched))).ToList();
        var roots = files.Select(file => StyleSelectors.Root(file.Text)).Where(root => root is not null).Select(root => root!).ToList();
        foreach (var file in styled)
        {
            foreach (var (style, attribute, property) in Animating(file.Root))
            {
                var targets = StyleSelectors.Matched(compilation, style).ToList();
                var other = setters.OrderBy(setter => Selector(setter.Style) == Selector(style) ? 0 : 1).FirstOrDefault(setter => setter.Property == property && (setter.Solid || property == "Foreground")
                    && (setter.Path == file.Path || setter.Wide || file.Wide)
                    && setter.Matched.Any(matched => targets.Any(target => StyleSelectors.Overlap((target.Type, target.Derived), (matched.Type, matched.Derived)))));
                if (other.Style is not null && !SetLocally(roots, style, property))
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.AnimatedGradientOverSetter, KeptMembers.At(file.Path, attribute), Selector(style), property, targets[0].Type.Name, Selector(other.Style)));
                }
            }
        }
    }

    /// <summary>Each style whose key frames set a property to a gradient brush, with that setter's <c>Property</c> attribute and the property's name.</summary>
    private static IEnumerable<(XElement Style, XAttribute Attribute, string Property)> Animating(XElement root) =>
        root.Descendants()
            .Where(element => element.Name.LocalName == "Style" && element.Attribute("Selector") is not null)
            .Select(style => (Style: style, Setter: style.Elements().Where(element => element.Name.LocalName == "Style.Animations").Descendants()
                .FirstOrDefault(setter => setter.Name.LocalName == "Setter" && setter.Parent?.Name.LocalName == "KeyFrame" && setter.Attribute("Property") is not null && Gradient(setter))))
            .Where(found => found.Setter is not null)
            .Select(found => (found.Style, found.Setter.Attribute("Property")!, Name(found.Setter.Attribute("Property")!.Value)));

    /// <summary>The styles and control themes setting a property outside any key frame, whether the value is a solid color, and the controls they match.</summary>
    private static IEnumerable<(XElement Style, string Property, bool Solid, List<(INamedTypeSymbol Type, bool Derived, bool Single)> Matched)> Setting(Compilation compilation, XElement root) =>
        root.Descendants()
            .Where(element => element.Name.LocalName == "Setter" && element.Parent?.Name.LocalName != "KeyFrame" && element.Attribute("Property") is not null)
            .Select(setter => (Setter: setter, Style: setter.Ancestors().FirstOrDefault(element => element.Name.LocalName is "Style" or "ControlTheme")))
            .Where(found => found.Style is not null)
            .Select(found => (Style: found.Style, Property: Name(found.Setter.Attribute("Property")!.Value), Solid: Solid(found.Setter), Matched: StyleSelectors.Matched(compilation, found.Style).ToList()))
            .Where(found => found.Matched.Count > 0);

    /// <summary>
    /// Whether the elements of the app's XAML the animating style's classes reach all set the property to a gradient
    /// themselves (<c>&lt;TextBlock.Foreground&gt;&lt;LinearGradientBrush&gt;</c>), a local value Avalonia's animation
    /// starts from, and at least one does; a style whose last selector names no class reaches every element of its type,
    /// which is left to the report.
    /// </summary>
    private static bool SetLocally(IEnumerable<XElement> roots, XElement style, string property)
    {
        var last = Selector(style).Split([' ', '>'], StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? string.Empty;
        var type = last.Split('.', ':', '[')[0];
        var classes = last.Split(':', '[')[0].Split('.').Skip(1).Where(name => name.Length > 0).ToList();
        if (type.Length == 0 || classes.Count == 0)
        {
            return false;
        }

        var elements = roots.SelectMany(root => root.DescendantsAndSelf()).ToList();
        var reached = elements
            .Where(element => element.Name.LocalName == type && element.Attribute("Classes")?.Value.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries) is { } names && classes.All(names.Contains))
            .ToList();
        return reached.Count > 0 && reached.All(element => element.Elements().Any(child => child.Name.LocalName == type + "." + property && Gradient(child))
            || (element.Attribute(property)?.Value is { } value && GradientResource(elements, value)));
    }

    /// <summary>
    /// Whether an attribute's value is a <c>{StaticResource Key}</c> every resource of that key in the app's XAML is a
    /// gradient brush of: the XAML compiler assigns the resource's brush itself, a local value as the property element's.
    /// </summary>
    private static bool GradientResource(IEnumerable<XElement> elements, string value)
    {
        var parts = value.Trim().Trim('{', '}').Split([' '], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || parts[0] != "StaticResource")
        {
            return false;
        }

        var keyed = elements.Where(element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Key" && attribute.Value == parts[1])).ToList();
        return keyed.Count > 0 && keyed.All(element => element.Name.LocalName.EndsWith("GradientBrush", StringComparison.Ordinal));
    }

    private static bool Gradient(XElement setter) =>
        setter.Descendants().Any(element => element.Name.LocalName.EndsWith("GradientBrush", StringComparison.Ordinal));

    private static bool Solid(XElement setter) =>
        setter.Attribute("Value")?.Value.Trim() is { Length: > 0 } value
            ? !value.StartsWith("{", StringComparison.Ordinal)
            : setter.Descendants().Any(element => element.Name.LocalName == "SolidColorBrush");

    private static string Name(string property)
    {
        var name = property.Trim().Trim('(', ')');
        return name.Substring(name.LastIndexOf('.') + 1);
    }

    private static string Selector(XElement style) =>
        style.Attribute("Selector")?.Value ?? style.Attribute("TargetType")?.Value ?? string.Empty;
}
