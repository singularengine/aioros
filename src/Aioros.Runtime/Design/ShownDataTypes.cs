using System.Xml;
using System.Xml.Linq;

namespace Aioros.Runtime.Design;

/// <summary>
/// The type a XAML text binds: its root's <c>x:DataType</c>, its prefix resolved through the root's <c>using:</c> or
/// <c>clr-namespace:</c> declaration to the type's full name, read from the text a source shows now rather than from the
/// build, as Storybook and React Fast Refresh read a component's current text.
/// </summary>
public static class ShownDataTypes
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>The full name of the type the text's root binds, or <see langword="null"/> when it binds none, names no CLR namespace, or does not parse.</summary>
    public static string? Of(string xaml)
    {
        ArgumentNullException.ThrowIfNull(xaml);
        XElement? root;
        try
        {
            root = XDocument.Parse(xaml).Root;
        }
        catch (XmlException)
        {
            return null;
        }

        if (root?.Attribute(Xaml + "DataType")?.Value.Trim() is not { Length: > 0 } bound)
        {
            return null;
        }

        var colon = bound.IndexOf(':', StringComparison.Ordinal);
        var name = colon < 0 ? bound : bound[(colon + 1)..];
        return root.GetNamespaceOfPrefix(colon < 0 ? string.Empty : bound[..colon])?.NamespaceName is { } space && Clr(space) is { } clr
            ? clr + "." + name
            : null;
    }

    private static string? Clr(string space) =>
        space.StartsWith("using:", StringComparison.Ordinal) ? space["using:".Length..]
            : space.StartsWith("clr-namespace:", StringComparison.Ordinal) ? space["clr-namespace:".Length..].Split(';', 2)[0]
            : null;
}
