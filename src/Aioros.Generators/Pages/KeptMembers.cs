using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Aioros.Generators.Pages;

/// <summary>
/// The members a page's or a layout's file names in <c>a:Web.Forget</c>, which its snapshot leaves out, and in
/// <c>a:Web.Keep</c>, the given members (a service's object, the loaders' data) it holds as well. Both are resolved at
/// build time against the model and the member paths of the data contexts on the way to the element, as compiled
/// bindings resolve their paths: a member that does not exist is a build error at the attribute (<c>AIOROS041</c>).
/// </summary>
internal static class KeptMembers
{
    public const string AiorosNamespace = "https://aioros.dev";

    private const string XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>The names, last segment only, every file lists in <c>a:Web.Keep</c>, read before any model is known.</summary>
    public static HashSet<string> Named(IEnumerable<string> texts)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var text in texts.Where(static text => text.IndexOf("Web.Keep", StringComparison.Ordinal) >= 0))
        {
            if (Parse(text) is { } root)
            {
                names.UnionWith(Attributes(root, "Web.Keep").SelectMany(Names).Select(static name => name.Substring(name.LastIndexOf('.') + 1)));
            }
        }

        return names;
    }

    /// <summary>The paths, from the file's model, the file forgets and keeps, with where each keep is written; each that does not resolve reported.</summary>
    public static (List<string> Forgotten, List<(string Path, Location At)> Kept) Lists(GeneratorOutput output, Compilation compilation, string file, string text, INamedTypeSymbol? model)
    {
        if (Parse(text) is not { } root)
        {
            return ([], []);
        }

        var kept = new List<(string Path, Location At)>();
        var forgotten = Paths(output, compilation, file, root, model, "Web.Forget", static (_, _) => { });
        Paths(output, compilation, file, root, model, "Web.Keep", (path, at) => kept.Add((path, at)));
        return (forgotten, kept);
    }

    /// <summary>The location of the file's <c>x:DataType</c>, where state its model cannot carry is reported for want of a declaration.</summary>
    public static Location DataType(string file, string text) =>
        Parse(text)?.Attribute(XName.Get("DataType", XamlNamespace)) is { } type ? At(file, type) : Location.None;

    private static XElement? Parse(string text)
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

    private static IEnumerable<XAttribute> Attributes(XElement root, string name) =>
        root.DescendantsAndSelf().Select(element => element.Attribute(XName.Get(name, AiorosNamespace))).OfType<XAttribute>();

    /// <summary>The paths, from the file's model, a file lists in an attribute of the given name; each that does not resolve to a member reported.</summary>
    private static List<string> Paths(GeneratorOutput output, Compilation compilation, string file, XElement root, INamedTypeSymbol? model, string attributeName, Action<string, Location> found)
    {
        var paths = new List<string>();
        foreach (var attribute in Attributes(root, attributeName))
        {
            var at = At(file, attribute);
            var prefix = Prefix(attribute.Parent!, root, out var unknown);
            foreach (var name in Names(attribute))
            {
                var path = prefix.Length == 0 ? name : prefix + "." + name;
                if (unknown is not null || model is null)
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnknownKeptMember, at, "a:" + attributeName, name, unknown ?? "but the file names no view model in its x:DataType"));
                }
                else if (Exists(compilation, model, path) is { } missing)
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnknownKeptMember, at, "a:" + attributeName, name, $"which '{missing}' does not have as a property or a field"));
                }
                else
                {
                    paths.Add(path);
                    found(path, at);
                }
            }
        }

        return paths;
    }

    private static IEnumerable<string> Names(XAttribute attribute) =>
        attribute.Value.Split(',').Select(name => name.Trim()).Where(name => name.Length > 0);

    /// <summary>The type on a path that lacks the next member, or nothing when every member exists.</summary>
    private static string? Exists(Compilation compilation, INamedTypeSymbol model, string path)
    {
        ITypeSymbol owner = model;
        foreach (var segment in path.Split('.'))
        {
            if (Member(compilation, owner, segment) is not { } next)
            {
                return owner.ToDisplayString();
            }

            owner = next;
        }

        return null;
    }

    /// <summary>The type of a member of <paramref name="owner"/>: a readable property (a toolkit's generated one included) or a field.</summary>
    public static ITypeSymbol? Member(Compilation compilation, ITypeSymbol owner, string name) =>
        Find(compilation, owner, name) ?? Field(owner, name)?.Type;

    private static IFieldSymbol? Field(ITypeSymbol type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers(name).OfType<IFieldSymbol>().FirstOrDefault(static field => !field.IsStatic) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The location of an attribute in its file, by its line and column.</summary>
    public static Location At(string file, XAttribute attribute)
    {
        var line = attribute as IXmlLineInfo;
        var start = line.HasLineInfo() ? new LinePosition(line.LineNumber - 1, line.LinePosition - 1) : default;
        return Location.Create(file, default, new LinePositionSpan(start, new LinePosition(start.Line, start.Character + attribute.Name.LocalName.Length + 2)));
    }

    /// <summary>
    /// The member path from the file's model to the element's data context: the paths of the <c>DataContext</c> bindings
    /// on the way, or nothing, with why, when one is not a member path or the element is inside a template.
    /// </summary>
    private static string Prefix(XElement element, XElement root, out string? unknown)
    {
        unknown = null;
        var segments = new List<string>();
        for (var current = element; current is not null && current != root; current = current.Parent)
        {
            if (current.Name.LocalName.EndsWith("Template", StringComparison.Ordinal) || current.Name.LocalName is "Style" or "Styles" || current.Name.LocalName.EndsWith(".Resources", StringComparison.Ordinal))
            {
                unknown = "but it is inside a template, whose data context is chosen at run time; list it on the page's or the layout's elements";
                return string.Empty;
            }

            if (current.Attribute("DataContext") is { } context)
            {
                if (XamlPage.Path(context.Value) is not { } path || path.IndexOf('[') >= 0)
                {
                    unknown = $"but the data context of {current.Name.LocalName} is not a member path of the model ('{context.Value}')";
                    return string.Empty;
                }

                segments.Insert(0, path);
            }
        }

        return string.Join(".", segments);
    }

    /// <summary>
    /// The type of a readable property: a declared one, or the one CommunityToolkit.Mvvm or ReactiveUI generates from an
    /// <c>[ObservableProperty]</c> or <c>[Reactive]</c> field (<c>_selectedName</c> gives <c>SelectedName</c>), which
    /// another generator's output hides from this one.
    /// </summary>
    private static ITypeSymbol? Find(Compilation compilation, ITypeSymbol type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault(property => !property.IsStatic && !property.IsIndexer
                && property.GetMethod is { } getter && compilation.IsSymbolAccessibleWithin(getter, compilation.Assembly)) is { } found)
            {
                return found.Type;
            }

            if (Plans.PlanAccessors.Candidates(current.GetMembers()).FirstOrDefault(candidate => candidate is { Generated: true, Type: not null, Symbol: IFieldSymbol } && candidate.Name == name) is { } generated)
            {
                return generated.Type;
            }
        }

        return null;
    }
}
