using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Xml;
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
    private static readonly string[] Namespaces = ["Avalonia.Controls", "Avalonia.Controls.Shapes", "Avalonia.Controls.Primitives", "Avalonia.Controls.Presenters", "Avalonia.Controls.Documents", "Avalonia.Layout", "Avalonia.Media", "Avalonia"];

    private static readonly ImmutableHashSet<SpecialType> Numbers = ImmutableHashSet.Create(
        SpecialType.System_Boolean, SpecialType.System_Byte, SpecialType.System_Int16, SpecialType.System_Int32, SpecialType.System_Int64, SpecialType.System_UInt16,
        SpecialType.System_UInt32, SpecialType.System_UInt64, SpecialType.System_Single, SpecialType.System_Double, SpecialType.System_Decimal);

    private static readonly ImmutableHashSet<string> Animated = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Avalonia.Media.IEffect", "Avalonia.Media.BoxShadow", "Avalonia.Media.BoxShadows", "Avalonia.Media.IBrush", "Avalonia.CornerRadius", "Avalonia.Media.Color",
        "Avalonia.Media.FontVariationSettings", "Avalonia.Vector", "Avalonia.Point", "Avalonia.Rect", "Avalonia.RelativePoint", "Avalonia.RelativeScalar", "Avalonia.Size", "Avalonia.Thickness");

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
        Root(text) is { } root
            ? root.Descendants()
                .Where(element => element.Name.LocalName == "Setter" && element.Parent?.Name.LocalName == "KeyFrame" && element.Attribute("Property") is not null)
                .Select(setter => (Property: setter.Attribute("Property")!, Type: Resolve(compilation, setter, setter.Attribute("Property")!.Value)))
                .Where(found => found.Type is not null && !Animates(found.Type))
                .Select(found => (found.Property, found.Type!))
            : [];

    private static string Hint(string type) => type is "Avalonia.Media.ITransform" or "Avalonia.Media.Transform"
        ? "Animate the members of a TransformGroup set as the control's RenderTransform instead (RotateTransform.Angle, ScaleTransform.ScaleX, TranslateTransform.X), or move it with a TransformOperationsTransition"
        : "Animate a property Avalonia interpolates instead (a number, a color, a brush, a thickness, a point, a size or a corner radius), or set it with a style's setter";

    private static XElement? Root(string text)
    {
        try
        {
            return XDocument.Parse(text, LoadOptions.SetLineInfo).Root;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>The type of the property a key frame's setter names, or nothing when the build cannot tell.</summary>
    private static ITypeSymbol? Resolve(Compilation compilation, XElement setter, string property)
    {
        var name = property.Trim().Trim('(', ')');
        if (name.IndexOf(':') >= 0)
        {
            return null;
        }

        var dot = name.LastIndexOf('.');
        var owner = dot > 0 ? Type(compilation, name.Substring(0, dot)) : Target(compilation, setter);
        return owner is null ? null : Property(owner, dot > 0 ? name.Substring(dot + 1) : name);
    }

    private static INamedTypeSymbol? Target(Compilation compilation, XElement setter)
    {
        for (var element = setter.Parent; element is not null; element = element.Parent)
        {
            if (element.Name.LocalName == "ControlTheme")
            {
                return element.Attribute("TargetType") is { } target ? Type(compilation, target.Value.Replace("{x:Type", string.Empty).Trim('{', '}', ' ')) : null;
            }

            if (element.Name.LocalName == "Style" && element.Attribute("Selector") is { } selector)
            {
                var last = Last(selector.Value);
                if (!last.StartsWith("^", StringComparison.Ordinal))
                {
                    return TypeOf(compilation, last);
                }
            }
        }

        return null;
    }

    /// <summary>The selector's last step, after its last descendant or child combinator.</summary>
    private static string Last(string selector)
    {
        var depth = 0;
        var start = 0;
        for (var i = 0; i < selector.Length; i++)
        {
            var c = selector[i];
            depth += c == '(' ? 1 : c == ')' ? -1 : 0;
            if (depth == 0 && (char.IsWhiteSpace(c) || c == '>'))
            {
                start = i + 1;
            }
        }

        return selector.Substring(start).Trim();
    }

    private static INamedTypeSymbol? TypeOf(Compilation compilation, string step)
    {
        if (step.StartsWith(":is(", StringComparison.Ordinal))
        {
            var end = step.IndexOf(')');
            return end > 4 ? Type(compilation, step.Substring(4, end - 4).Trim()) : null;
        }

        var length = 0;
        while (length < step.Length && (char.IsLetterOrDigit(step[length]) || step[length] == '_'))
        {
            length++;
        }

        return Type(compilation, length == 0 ? "Control" : step.Substring(0, length));
    }

    private static INamedTypeSymbol? Type(Compilation compilation, string name) =>
        name.Length == 0 || name.IndexOfAny([':', '|', '.']) >= 0
            ? null
            : Namespaces.Select(space => compilation.GetTypeByMetadataName(space + "." + name)).FirstOrDefault(type => type is not null);

    private static ITypeSymbol? Property(INamedTypeSymbol owner, string name)
    {
        for (var type = owner; type is not null; type = type.BaseType)
        {
            if (type.GetMembers(name + "Property").OfType<IFieldSymbol>().FirstOrDefault(field => field.IsStatic) is { Type: INamedTypeSymbol { IsGenericType: true } property }
                && property.Name is "StyledProperty" or "AttachedProperty")
            {
                return property.TypeArguments[0];
            }
        }

        return null;
    }

    private static bool Animates(ITypeSymbol type)
    {
        var value = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;
        if (Numbers.Contains(value.SpecialType))
        {
            return true;
        }

        var kinds = value.AllInterfaces.Cast<ITypeSymbol>().Prepend(value);
        for (var base_ = value.BaseType; base_ is not null; base_ = base_.BaseType)
        {
            kinds = kinds.Append(base_);
        }

        return kinds.Any(kind => Animated.Contains(kind.OriginalDefinition.ToDisplayString()));
    }
}
