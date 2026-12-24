using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// Reports a style animation's key frame that sets a property Avalonia has no animator for (<c>AIOROS064</c>): Avalonia's
/// <c>Animation</c> picks an animator by the property's type and throws "No animator registered for the property" when
/// the style applies, during the window's first layout, so the desktop window never opens. The property is resolved on
/// the type the style's selector ends with, or on the owner the setter names (<c>RotateTransform.Angle</c>); a property
/// the build cannot resolve is left alone.
/// </summary>
internal static class UnanimatedKeyFrames
{
    private static readonly SymbolDisplayFormat FullName = new(typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces);

    public static void Report(GeneratorOutput output, Compilation compilation, ImmutableArray<(string Path, string Text)> files)
    {
        foreach (var file in files.Where(file => file.Text.IndexOf("KeyFrame", StringComparison.Ordinal) >= 0))
        {
            foreach (var (property, type) in Unanimated(compilation, file.Text))
            {
                var name = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString();
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnanimatedKeyFrame, KeptMembers.At(file.Path, property), property.Value, name, Hint(name)));
            }
        }
    }

    private static IEnumerable<(XAttribute Property, ITypeSymbol Type)> Unanimated(Compilation compilation, string text) =>
        StyleSelectors.Root(text) is { } root
            ? root.Descendants()
                .Where(element => element.Name.LocalName == "Setter" && element.Parent?.Name.LocalName == "KeyFrame" && element.Attribute("Property") is not null)
                .Select(setter => (Property: setter.Attribute("Property")!, Type: Resolve(compilation, setter, setter.Attribute("Property")!.Value)))
                .Where(found => found.Type is not null && !Animates(found.Type))
                .Select(found => (found.Property, found.Type!))
            : [];

    private static string Hint(string type) => type is "Avalonia.Media.ITransform" or "Avalonia.Media.Transform"
        ? "Animate the members of a TransformGroup set as the control's RenderTransform instead (RotateTransform.Angle, ScaleTransform.ScaleX, TranslateTransform.X), or move it with a TransformOperationsTransition"
        : "Animate a property Avalonia interpolates instead (a number, a color, a brush, a thickness, a point, a size or a corner radius), or set it with a style's setter";

    /// <summary>The type of the property a key frame's setter names, or nothing when the build cannot tell.</summary>
    private static ITypeSymbol? Resolve(Compilation compilation, XElement setter, string property)
    {
        var name = property.Trim().Trim('(', ')');
        if (name.IndexOf(':') >= 0)
        {
            return null;
        }

        var dot = name.LastIndexOf('.');
        var owner = dot > 0 ? StyleSelectors.Type(compilation, name.Substring(0, dot)) : StyleSelectors.Target(compilation, setter);
        return owner is null ? null : StyleSelectors.PropertyType(owner, dot > 0 ? name.Substring(dot + 1) : name);
    }

    private static bool Animates(ITypeSymbol type)
    {
        var value = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;
        var kinds = value.AllInterfaces.Cast<ITypeSymbol>().Prepend(value);
        for (var base_ = value.BaseType; base_ is not null; base_ = base_.BaseType)
        {
            kinds = kinds.Append(base_);
        }

        return kinds.Any(kind => AvaloniaAnimators.Types.Contains(kind.OriginalDefinition.ToDisplayString(FullName)));
    }
}
