using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// Refuses page state carried by hand through <c>a:Web.State</c> in the app's own XAML (<c>AIOROS040</c>): a name in it
/// for a property the element (or the style that sets it) binds to its model, in any binding and any mode, or for an
/// attached property the app registers, is a view model's state serialized by hand, which <c>a:Web.Keep</c> keeps. A
/// control's own property it does not bind, such as a text box's <c>CaretIndex</c>, is what <c>a:Web.State</c> is for,
/// and stays valid. A binding set in code-behind is out of the generator's sight.
/// </summary>
internal static class StateWorkarounds
{
    private const string WebState = "Web.State";

    public static void Report(SourceProductionContext output, Compilation compilation, ImmutableArray<(string Path, string Text)> files)
    {
        foreach (var file in files)
        {
            if (file.Text.IndexOf(WebState, StringComparison.Ordinal) < 0 || Root(file.Text) is not { } root)
            {
                continue;
            }

            foreach (var (at, owner, names, sets) in Elements(root).Concat(Styles(root)))
            {
                foreach (var name in names.Split(',').Select(name => name.Trim()).Where(name => name.Length > 0))
                {
                    if (Why(compilation, sets, name) is { } why)
                    {
                        output.ReportDiagnostic(Diagnostic.Create(Diagnostics.StateForPageState, KeptMembers.At(file.Path, at), owner, name, why));
                    }
                }
            }
        }
    }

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

    /// <summary>Each element's <c>a:Web.State</c>, with what the element sets: its attributes and its property elements.</summary>
    private static IEnumerable<(XAttribute At, string Owner, string Names, List<Set> Sets)> Elements(XElement root) =>
        root.DescendantsAndSelf()
            .Select(element => (Element: element, State: element.Attribute(XName.Get(WebState, KeptMembers.AiorosNamespace))))
            .Where(found => found.State is not null)
            .Select(found => (found.State, found.Element.Name.LocalName, found.State.Value, Sets(found.Element)));

    /// <summary>Each style's or control theme's <c>a:Web.State</c> setter, with what its other setters set.</summary>
    private static IEnumerable<(XAttribute At, string Owner, string Names, List<Set> Sets)> Styles(XElement root)
    {
        foreach (var style in root.DescendantsAndSelf().Where(element => element.Name.LocalName is "Style" or "ControlTheme"))
        {
            var setters = style.Elements().Where(element => element.Name.LocalName == "Setter" && element.Attribute("Property") is not null).ToList();
            var sets = setters.Select(setter => Setter(setter)).ToList();
            foreach (var setter in setters.Where(setter => Setter(setter) is { Namespace: KeptMembers.AiorosNamespace, Name: WebState }))
            {
                if (setter.Attribute("Value") is { } names)
                {
                    yield return (names, "a style's setter", names.Value, sets);
                }
            }
        }
    }

    private static List<Set> Sets(XElement element)
    {
        var sets = element.Attributes()
            .Where(attribute => !attribute.IsNamespaceDeclaration && attribute.Name.NamespaceName != KeptMembers.AiorosNamespace)
            .Select(attribute => new Set(attribute.Name.LocalName, attribute.Name.NamespaceName, Bound(attribute.Value)))
            .ToList();
        foreach (var child in element.Elements().Where(child => child.Name.LocalName.IndexOf('.') > 0))
        {
            var own = child.Name.Namespace == element.Name.Namespace && child.Name.LocalName.StartsWith(element.Name.LocalName + ".", StringComparison.Ordinal);
            var bound = child.Elements().Any(Binding);
            sets.Add(own ? new Set(child.Name.LocalName.Substring(element.Name.LocalName.Length + 1), string.Empty, bound) : new Set(child.Name.LocalName, child.Name.NamespaceName, bound));
        }

        return sets;
    }

    private static Set Setter(XElement setter)
    {
        var property = setter.Attribute("Property")!.Value.Trim();
        var colon = property.IndexOf(':');
        var space = colon > 0 ? setter.GetNamespaceOfPrefix(property.Substring(0, colon))?.NamespaceName ?? string.Empty : string.Empty;
        var bound = setter.Attribute("Value") is { } value
            ? Bound(value.Value)
            : setter.Elements().Where(child => child.Name.LocalName == "Setter.Value").SelectMany(child => child.Elements()).Any(Binding);
        return new Set(property.Substring(colon + 1), space, bound);
    }

    private static string? Why(Compilation compilation, List<Set> sets, string name)
    {
        var named = sets.Where(set => set.Name == name || set.Name.EndsWith("." + name, StringComparison.Ordinal)).ToList();
        if (named.Any(set => set.IsBound))
        {
            return "a property it binds to its view model";
        }

        var dot = name.IndexOf('.');
        return dot > 0 && named.Any(set => XamlPage.Clr(set.Namespace) is { } space && compilation.GetTypeByMetadataName(space + "." + name.Substring(0, dot)) is { } owner && Owned(compilation, owner.ContainingAssembly))
            ? "an attached property of this app"
            : null;
    }

    /// <summary>Whether a value is a binding, of any kind and in any mode.</summary>
    private static bool Bound(string value)
    {
        var text = value.Trim();
        if (!text.StartsWith("{", StringComparison.Ordinal) || !text.EndsWith("}", StringComparison.Ordinal))
        {
            return false;
        }

        var kind = new string(text.Substring(1).TakeWhile(character => character != ' ' && character != '}').ToArray());
        return BindingKind(kind.Substring(kind.IndexOf(':') + 1));
    }

    private static bool Binding(XElement element) => BindingKind(element.Name.LocalName);

    private static bool BindingKind(string kind) => kind is "Binding" or "CompiledBinding" or "ReflectionBinding" or "MultiBinding";

    /// <summary>Whether an assembly is the app's: this project's, or a project of the app it references, not a package's or the framework's.</summary>
    private static bool Owned(Compilation compilation, IAssemblySymbol assembly)
    {
        if (SymbolEqualityComparer.Default.Equals(assembly, compilation.Assembly))
        {
            return true;
        }

        if (assembly.Name.StartsWith("Aioros", StringComparison.Ordinal) || assembly.Name.StartsWith("Avalonia", StringComparison.Ordinal) || assembly.Name.StartsWith("System", StringComparison.Ordinal) || assembly.Name.StartsWith("Microsoft", StringComparison.Ordinal))
        {
            return false;
        }

        var path = (compilation.GetMetadataReference(assembly) as PortableExecutableReference)?.FilePath?.Replace('\\', '/') ?? string.Empty;
        return path.IndexOf("/.nuget/packages/", StringComparison.OrdinalIgnoreCase) < 0 && path.IndexOf("/packs/", StringComparison.OrdinalIgnoreCase) < 0;
    }

    /// <summary>A property an element or a style sets: its name (owner-qualified for an attached one), the XML namespace of its owner, and whether its value is a binding.</summary>
    private sealed class Set(string name, string space, bool bound)
    {
        public string Name { get; } = name;

        public string Namespace { get; } = space;

        public bool IsBound { get; } = bound;
    }
}
