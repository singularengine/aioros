using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// What an app's XAML styles select, read the way Avalonia's selector parser reads them: the type a style's selector ends
/// with, whether it takes that type alone (<c>Border</c>) or the types deriving from it too (<c>:is(Border)</c>, or any
/// control when the step names no type), and whether the selector is a single step, which Avalonia tests on the control
/// alone, its classes and pseudo-classes changing whether it matches but not whether the style attaches to it.
/// </summary>
internal static class StyleSelectors
{
    private static readonly string[] Namespaces = ["Avalonia.Controls", "Avalonia.Controls.Shapes", "Avalonia.Controls.Primitives", "Avalonia.Controls.Presenters", "Avalonia.Controls.Documents", "Avalonia.Layout", "Avalonia.Media", "Avalonia"];

    public static XElement? Root(string text)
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

    /// <summary>The type a setter's properties resolve on: its control theme's target type, or the type its style's selector ends with.</summary>
    public static INamedTypeSymbol? Target(Compilation compilation, XElement setter)
    {
        for (var element = setter.Parent; element is not null; element = element.Parent)
        {
            if (element.Name.LocalName == "ControlTheme")
            {
                return element.Attribute("TargetType") is { } target ? Type(compilation, TargetName(target.Value)) : null;
            }

            if (element.Name.LocalName == "Style" && element.Attribute("Selector") is { } selector)
            {
                var last = Last(selector.Value);
                if (!last.StartsWith("^", StringComparison.Ordinal))
                {
                    return TypeOf(compilation, last).Type;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// The types of the controls a style or a control theme attaches to, one for each of its selector's alternatives
    /// (a nested <c>^</c> step taking its parent's), with whether each takes derived types and is a single step.
    /// </summary>
    public static IEnumerable<(INamedTypeSymbol Type, bool Derived, bool Single)> Matched(Compilation compilation, XElement style)
    {
        if (style.Name.LocalName == "ControlTheme")
        {
            return style.Attribute("TargetType") is { } target && Type(compilation, TargetName(target.Value)) is { } type ? [(type, false, true)] : [];
        }

        if (style.Name.LocalName != "Style" || style.Attribute("Selector") is not { } selector)
        {
            return [];
        }

        var parent = style.Ancestors().FirstOrDefault(element => element.Name.LocalName is "Style" or "ControlTheme");
        return Alternatives(selector.Value).SelectMany(alternative => MatchedBy(compilation, alternative, parent));
    }

    public static bool Overlap((INamedTypeSymbol Type, bool Derived) first, (INamedTypeSymbol Type, bool Derived) second) =>
        (second.Derived ? Is(first.Type, second.Type) : SymbolEqualityComparer.Default.Equals(first.Type, second.Type))
        || (first.Derived && Is(second.Type, first.Type));

    public static INamedTypeSymbol? Type(Compilation compilation, string name) =>
        name.Length == 0 || name.IndexOfAny([':', '|', '.']) >= 0
            ? null
            : Namespaces.Select(space => compilation.GetTypeByMetadataName(space + "." + name)).FirstOrDefault(type => type is not null);

    /// <summary>The type of a styled or attached property the owner or one of its bases registers, or nothing.</summary>
    public static ITypeSymbol? PropertyType(INamedTypeSymbol owner, string name)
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

    /// <summary>Whether the type is the other or derives from it.</summary>
    public static bool Is(INamedTypeSymbol type, INamedTypeSymbol from)
    {
        for (var base_ = type; base_ is not null; base_ = base_.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(base_, from))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<(INamedTypeSymbol Type, bool Derived, bool Single)> MatchedBy(Compilation compilation, string alternative, XElement? parent)
    {
        var last = Last(alternative);
        var single = last == alternative;
        if (last.StartsWith("^", StringComparison.Ordinal))
        {
            return parent is null ? [] : Matched(compilation, parent).Select(matched => (matched.Type, matched.Derived, matched.Single && single));
        }

        var (type, derived) = TypeOf(compilation, last);
        return type is null ? [] : [(type, derived, single)];
    }

    private static string TargetName(string value) => value.Replace("{x:Type", string.Empty).Trim('{', '}', ' ');

    private static IEnumerable<string> Alternatives(string selector)
    {
        var depth = 0;
        var start = 0;
        for (var i = 0; i < selector.Length; i++)
        {
            depth += selector[i] == '(' ? 1 : selector[i] == ')' ? -1 : 0;
            if (depth == 0 && selector[i] == ',')
            {
                yield return selector.Substring(start, i - start).Trim();
                start = i + 1;
            }
        }

        yield return selector.Substring(start).Trim();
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

    private static (INamedTypeSymbol? Type, bool Derived) TypeOf(Compilation compilation, string step)
    {
        if (step.StartsWith(":is(", StringComparison.Ordinal))
        {
            var end = step.IndexOf(')');
            return (end > 4 ? Type(compilation, step.Substring(4, end - 4).Trim()) : null, true);
        }

        var length = 0;
        while (length < step.Length && (char.IsLetterOrDigit(step[length]) || step[length] == '_'))
        {
            length++;
        }

        return length == 0 ? (Type(compilation, "Control"), true) : (Type(compilation, step.Substring(0, length)), false);
    }
}
