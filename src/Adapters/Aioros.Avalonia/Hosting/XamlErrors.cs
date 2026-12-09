using System.Xml;
using System.Xml.Linq;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The place in its text where XAML failed to load: the line and column the parser or the XAML compiler names (their
/// exceptions are <see cref="XmlException"/>s), line 1, column 1 for a text with no root element, and the second element
/// carrying a repeated name, which Avalonia's name scope reports without a place.
/// </summary>
internal static class XamlErrors
{
    private static readonly XName XamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");

    public static XamlError Of(Exception error, string xaml) =>
        Positioned(error) is { } xml
            ? new XamlError(error.Message, Math.Max(xml.LineNumber, 1), Math.Max(xml.LinePosition, 1))
            : error is ArgumentException && Repeated(xaml) is { } repeated
                ? new XamlError(error.Message, ((IXmlLineInfo)repeated).LineNumber, ((IXmlLineInfo)repeated).LinePosition)
                : new XamlError(error.Message, null, null);

    private static XmlException? Positioned(Exception? error)
    {
        for (; error is not null; error = error.InnerException)
        {
            if (error is XmlException xml)
            {
                return xml;
            }
        }

        return null;
    }

    private static XElement? Repeated(string xaml)
    {
        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in Scoped(XDocument.Parse(xaml, LoadOptions.SetLineInfo).Root!))
        {
            if ((element.Attribute(XamlName) ?? element.Attribute("Name"))?.Value is { } name && !named.Add(name))
            {
                return element;
            }
        }

        return null;
    }

    /// <summary>The elements in the root's name scope, in document order: a template's content has a scope of its own.</summary>
    private static IEnumerable<XElement> Scoped(XElement element)
    {
        yield return element;
        foreach (var child in element.Elements().Where(child => !child.Name.LocalName.EndsWith("Template", StringComparison.Ordinal)))
        {
            foreach (var scoped in Scoped(child))
            {
                yield return scoped;
            }
        }
    }
}
