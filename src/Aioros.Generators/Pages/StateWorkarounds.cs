using System;
using System.Collections.Immutable;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// Refuses page state carried by hand through <c>a:Web.State</c> in the app's own XAML (<c>AIOROS040</c>): a name in it
/// for an attached property the app registers, or for a property the element binds two way to its model, is a view
/// model's state serialized by hand, which <c>a:Web.Keep</c> keeps. A control's own property it does not bind two way,
/// such as a text box's <c>CaretIndex</c>, is what <c>a:Web.State</c> is for, and stays valid.
/// </summary>
internal static class StateWorkarounds
{
    public static void Report(SourceProductionContext output, Compilation compilation, ImmutableArray<(string Path, string Text)> files)
    {
        foreach (var file in files)
        {
            if (file.Text.IndexOf("Web.State", StringComparison.Ordinal) < 0)
            {
                continue;
            }

            XElement root;
            try
            {
                root = XDocument.Parse(file.Text, LoadOptions.SetLineInfo).Root!;
            }
            catch (XmlException)
            {
                continue;
            }

            foreach (var (attribute, name, why) in root.DescendantsAndSelf()
                .Select(element => element.Attribute(XName.Get("Web.State", KeptMembers.AiorosNamespace))).OfType<XAttribute>()
                .SelectMany(attribute => attribute.Value.Split(',').Select(name => name.Trim()).Where(name => name.Length > 0).Select(name => (attribute, name, Why(compilation, attribute.Parent!, name))))
                .Where(found => found.Item3 is not null))
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.StateForPageState, KeptMembers.At(file.Path, attribute), attribute.Parent!.Name.LocalName, name, why));
            }
        }
    }

    private static string? Why(Compilation compilation, XElement element, string name)
    {
        var set = element.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == name && attribute.Name.NamespaceName != KeptMembers.AiorosNamespace);
        if (set is not null && TwoWay(set.Value))
        {
            return "a property it binds two way to its view model";
        }

        var dot = name.IndexOf('.');
        if (dot <= 0 || set is null || XamlPage.Clr(set.Name.NamespaceName) is not { } space)
        {
            return null;
        }

        return compilation.GetTypeByMetadataName(space + "." + name.Substring(0, dot)) is { } owner && Owned(compilation, owner.ContainingAssembly)
            ? "an attached property of this app"
            : null;
    }

    private static bool TwoWay(string value) =>
        XamlPage.Path(value) is not null && value.Replace(" ", string.Empty).IndexOf("Mode=TwoWay", StringComparison.Ordinal) >= 0;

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
}
