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
/// sets itself is a local value the animation starts from, and is never reported.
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
        foreach (var file in styled)
        {
            foreach (var (style, attribute, property) in Animating(file.Root))
            {
                var targets = StyleSelectors.Matched(compilation, style).ToList();
                var other = setters.OrderBy(setter => Selector(setter.Style) == Selector(style) ? 0 : 1).FirstOrDefault(setter => setter.Property == property && (setter.Solid || property == "Foreground")
                    && (setter.Path == file.Path || setter.Wide || file.Wide)
                    && setter.Matched.Any(matched => targets.Any(target => StyleSelectors.Overlap((target.Type, target.Derived), (matched.Type, matched.Derived)))));
                if (other.Style is not null)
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
