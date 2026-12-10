using System.Collections.Immutable;
using System.Xml;

namespace Aioros.Avalonia.Hosting.Incremental;

/// <summary>A place in a XAML text: the line and column of an element's name, as the XAML loader records it.</summary>
internal readonly record struct XamlPlace(int Line, int Column)
{
    public override string ToString() => $"{Line},{Column}";
}

/// <summary>
/// What an edit changed in a page's XAML: the elements that hold every change and can be swapped on their own, the
/// smallest first and then each one around it up to the root's content (<see cref="Swaps"/>, each in the old text and in
/// the new one; none when only the layout of the text changed), and where each unchanged element moved to. Null from <see cref="Find"/> when the edit cannot be isolated: the
/// root or its property elements changed, or the element names an element or reads one by name. React's reconciliation
/// keeps an element whose type and position did not change and replaces the subtree under one that did.
/// </summary>
internal sealed record XamlEdit(ImmutableArray<(XamlPlace Before, XamlPlace After)> Swaps, ImmutableDictionary<XamlPlace, XamlPlace> Moved)
{
    public static XamlEdit? Find(string before, string after)
    {
        if (Read(before) is not { } old || Read(after) is not { } edited)
        {
            return null;
        }

        if (Changed(old, edited) is not (var changed, _))
        {
            return new XamlEdit([], Moves(old, edited, null));
        }

        var owner = Swappable(changed);
        if (owner.Parent is null)
        {
            return null;
        }

        var (from, to) = Paired(edited, owner);
        if (Reads(from) || Reads(to))
        {
            return null;
        }

        var swaps = ImmutableArray.CreateBuilder<(XamlPlace, XamlPlace)>();
        for (var (inner, outer) = (from, to); inner.Parent is not null; (inner, outer) = (inner.Parent, outer.Parent!))
        {
            swaps.Add((inner.Place, outer.Place));
        }

        return new XamlEdit(swaps.ToImmutable(), Moves(old, edited, from));
    }

    private sealed class Node(string name, XamlPlace place, ImmutableArray<(string Name, string Value)> attributes, Node? parent)
    {
        public string Name { get; } = name;

        public XamlPlace Place { get; } = place;

        public ImmutableArray<(string Name, string Value)> Attributes { get; } = attributes;

        public System.Text.StringBuilder Content { get; } = new();

        public string Text => Content.ToString();

        public List<Node> Children { get; } = [];

        public Node? Parent { get; } = parent;

        public bool IsProperty => Name[(Name.IndexOf('}', StringComparison.Ordinal) + 1)..].Contains('.', StringComparison.Ordinal);

        public IEnumerable<Node> SelfAndDescendants() => Children.SelectMany(child => child.SelfAndDescendants()).Prepend(this);
    }

    private static Node? Read(string xaml)
    {
        try
        {
            using var reader = XmlReader.Create(new StringReader(xaml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, IgnoreComments = true, IgnoreProcessingInstructions = true });
            Node? root = null;
            var open = new Stack<Node>();
            while (reader.Read())
            {
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element:
                        var element = Element(reader, open);
                        root ??= element;
                        break;
                    case XmlNodeType.Text or XmlNodeType.CDATA when open.Count > 0:
                        open.Peek().Content.Append(reader.Value.Trim());
                        break;
                    case XmlNodeType.EndElement:
                        open.Pop();
                        break;
                }
            }

            return root;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static Node Element(XmlReader reader, Stack<Node> open)
    {
        var info = (IXmlLineInfo)reader;
        var place = new XamlPlace(info.LineNumber, info.LinePosition);
        var name = "{" + reader.NamespaceURI + "}" + reader.LocalName;
        var empty = reader.IsEmptyElement;
        var attributes = ImmutableArray.CreateBuilder<(string, string)>();
        for (var more = reader.MoveToFirstAttribute(); more; more = reader.MoveToNextAttribute())
        {
            attributes.Add(("{" + reader.NamespaceURI + "}" + reader.LocalName, reader.Value));
        }

        reader.MoveToElement();
        var parent = open.Count > 0 ? open.Peek() : null;
        var node = new Node(name, place, attributes.ToImmutable(), parent);
        parent?.Children.Add(node);
        if (!empty)
        {
            open.Push(node);
        }

        return node;
    }

    /// <summary>The closest pair of elements holding every difference between two elements, or null when they are the same.</summary>
    private static (Node Before, Node After)? Changed(Node before, Node after)
    {
        if (before.Name != after.Name || !before.Attributes.SequenceEqual(after.Attributes) || before.Text != after.Text || before.Children.Count != after.Children.Count)
        {
            return (before, after);
        }

        (Node, Node)? found = null;
        for (var index = 0; index < before.Children.Count; index++)
        {
            if (Changed(before.Children[index], after.Children[index]) is { } inner)
            {
                if (found is not null)
                {
                    return (before, after);
                }

                found = inner;
            }
        }

        return found;
    }

    /// <summary>
    /// The element a change belongs to that is a control placed in its parent's content: above any property element
    /// (a template, resources, styles), which belongs to the control that holds it.
    /// </summary>
    private static Node Swappable(Node changed)
    {
        var owner = changed;
        for (var node = changed; node is not null; node = node.Parent)
        {
            if (node.IsProperty)
            {
                owner = node.Parent!;
            }
        }

        return owner;
    }

    /// <summary>The element of the new text in the same place as an element of the old one, found by its path of child indexes.</summary>
    private static (Node Before, Node After) Paired(Node newRoot, Node owner)
    {
        var path = new Stack<int>();
        for (var node = owner; node.Parent is { } parent; node = parent)
        {
            path.Push(parent.Children.IndexOf(node));
        }

        var after = newRoot;
        foreach (var index in path)
        {
            after = after.Children[index];
        }

        return (owner, after);
    }

    /// <summary>Whether an element, or one inside it, names an element or reads one by name, which a swap could leave dangling.</summary>
    private static bool Reads(Node element) =>
        element.SelfAndDescendants().SelectMany(node => node.Attributes).Any(attribute =>
            attribute.Name.EndsWith("}Name", StringComparison.Ordinal) || attribute.Name.EndsWith("}ElementName", StringComparison.Ordinal)
            || attribute.Value.TrimStart().StartsWith('{') && (attribute.Value.Contains('#', StringComparison.Ordinal) || attribute.Value.Contains("ElementName", StringComparison.Ordinal)));

    private static ImmutableDictionary<XamlPlace, XamlPlace> Moves(Node before, Node after, Node? swapped)
    {
        var moved = ImmutableDictionary.CreateBuilder<XamlPlace, XamlPlace>();
        Pair(before, after, swapped, moved);
        return moved.ToImmutable();
    }

    private static void Pair(Node before, Node after, Node? swapped, ImmutableDictionary<XamlPlace, XamlPlace>.Builder moved)
    {
        if (before.Place != after.Place)
        {
            moved[before.Place] = after.Place;
        }

        if (ReferenceEquals(before, swapped) || before.Name != after.Name || before.Children.Count != after.Children.Count)
        {
            return;
        }

        for (var index = 0; index < before.Children.Count; index++)
        {
            Pair(before.Children[index], after.Children[index], swapped, moved);
        }
    }
}
