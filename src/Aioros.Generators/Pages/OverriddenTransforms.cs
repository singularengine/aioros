using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// Reports a style animation whose key frames set a transform's member (<c>RotateTransform.Angle</c>) on the controls of a
/// type another style sets <c>RenderTransform</c> on (<c>AIOROS065</c>). Avalonia attaches a style's animations to every
/// control its selector can match, whose classes only start and stop them, and its transform animator gives each of them
/// that has no transform yet a <c>TransformGroup</c> of its own as its local <c>RenderTransform</c>, before any style's
/// setter applies: the transform the other style sets, and any transition easing it, never shows on them. The rule holds
/// for an animated style whose selector is a single step (a combinator attaches it under its parent's match only) and a
/// style setting <c>RenderTransform</c> outside any key frame, in the same file or either of them in the app's styles (a
/// file whose root is <c>Application</c> or <c>Styles</c>), when one's type is the other's or derives from it as their
/// selectors take it.
/// </summary>
internal static class OverriddenTransforms
{
    private static readonly string[] Scopes = ["Application", "Styles"];

    public static void Report(GeneratorOutput output, Compilation compilation, ImmutableArray<(string Path, string Text)> files)
    {
        if (compilation.GetTypeByMetadataName("Avalonia.Media.Transform") is not { } transform)
        {
            return;
        }

        var styled = files.Where(file => file.Text.IndexOf("Style", StringComparison.Ordinal) >= 0)
            .Select(file => (file.Path, Root: StyleSelectors.Root(file.Text)))
            .Where(file => file.Root is not null)
            .Select(file => (file.Path, Root: file.Root!, Wide: Array.IndexOf(Scopes, file.Root!.Name.LocalName) >= 0))
            .ToList();
        var setters = styled.SelectMany(file => Transforming(compilation, file.Root).Select(found => (file.Path, file.Wide, found.Style, found.Matched))).ToList();
        foreach (var file in styled)
        {
            foreach (var (style, property) in Animating(compilation, file.Root, transform))
            {
                var targets = StyleSelectors.Matched(compilation, style).Where(target => target.Single).ToList();
                var other = setters.FirstOrDefault(setter => setter.Style != style && (setter.Path == file.Path || setter.Wide || file.Wide)
                    && setter.Matched.Any(matched => targets.Any(target => StyleSelectors.Overlap((target.Type, target.Derived), (matched.Type, matched.Derived)))));
                if (other.Style is not null)
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.OverriddenTransform, KeptMembers.At(file.Path, property), Selector(style), property.Value, targets[0].Type.Name, Selector(other.Style)));
                }
            }
        }
    }

    /// <summary>Each style animating a transform's member, with the first key frame setter that names one.</summary>
    private static IEnumerable<(XElement Style, XAttribute Property)> Animating(Compilation compilation, XElement root, INamedTypeSymbol transform) =>
        root.Descendants()
            .Where(element => element.Name.LocalName == "Style" && element.Attribute("Selector") is not null)
            .Select(style => (Style: style, Property: style.Elements().Where(element => element.Name.LocalName == "Style.Animations").Descendants()
                .Where(element => element.Name.LocalName == "Setter" && element.Parent?.Name.LocalName == "KeyFrame")
                .Select(setter => setter.Attribute("Property"))
                .FirstOrDefault(property => property is not null && Member(compilation, property.Value, transform))))
            .Where(found => found.Property is not null)
            .Select(found => (found.Style, found.Property));

    /// <summary>Whether a key frame's property is a transform's member Avalonia's transform animator plays (a number its owner, a transform, registers).</summary>
    private static bool Member(Compilation compilation, string property, INamedTypeSymbol transform)
    {
        var name = property.Trim().Trim('(', ')');
        var dot = name.LastIndexOf('.');
        return dot > 0
            && StyleSelectors.Type(compilation, name.Substring(0, dot)) is { } owner
            && StyleSelectors.Is(owner, transform)
            && StyleSelectors.PropertyType(owner, name.Substring(dot + 1)) is { SpecialType: SpecialType.System_Double };
    }

    /// <summary>The styles and control themes setting <c>RenderTransform</c> outside any key frame, with the controls they match.</summary>
    private static IEnumerable<(XElement Style, List<(INamedTypeSymbol Type, bool Derived, bool Single)> Matched)> Transforming(Compilation compilation, XElement root) =>
        root.Descendants()
            .Where(element => element.Name.LocalName == "Setter" && element.Parent?.Name.LocalName != "KeyFrame" && Transform(element.Attribute("Property")?.Value))
            .Select(setter => setter.Ancestors().FirstOrDefault(element => element.Name.LocalName is "Style" or "ControlTheme"))
            .OfType<XElement>()
            .Distinct()
            .Select(style => (Style: style, Matched: StyleSelectors.Matched(compilation, style).ToList()))
            .Where(found => found.Matched.Count > 0);

    private static bool Transform(string? property) =>
        property?.Trim() is { } name && (name == "RenderTransform" || name.EndsWith(".RenderTransform", StringComparison.Ordinal));

    private static string Selector(XElement style) =>
        style.Attribute("Selector")?.Value ?? style.Attribute("TargetType")?.Value ?? string.Empty;
}
