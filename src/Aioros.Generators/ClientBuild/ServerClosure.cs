using System;
using System.Collections.Generic;
using System.Linq;

namespace Aioros.Generators.ClientBuild;

/// <summary>
/// Which of an app's libraries only its server needs, from the description MSBuild writes of its references: the
/// libraries marked <c>Aioros="Server"</c>, the package graph of its assets file and the assembly of each reference.
/// A library is server-only when a server reference brings it and no client reference does; a server reference that a
/// client reference brings anyway is a leak, since the installed client still carries it. Each line holds fields
/// separated by <c>|</c>: <c>reference|assembly|library|marker</c>, <c>edge|parent|child</c> (an empty parent is the app),
/// <c>server|library</c> and <c>client|library</c>, a package marked <c>Aioros="Client"</c>, whose assemblies and those of
/// every package it brings client code may use even when they are a known server-only library (<see cref="ServerLibraries"/>).
/// </summary>
internal sealed class ServerClosure
{
    private const string Marked = "referenced with Aioros=\"Server\"";

    private ServerClosure(Dictionary<string, string> libraries, Dictionary<string, string> assemblies, List<(string Server, string Path)> leaks, HashSet<string> contracts, HashSet<string> clients, HashSet<string> references, List<(string Library, string Path)> carried)
    {
        Libraries = libraries;
        Assemblies = assemblies;
        Leaks = leaks;
        Contracts = contracts;
        Clients = clients;
        References = references;
        Carried = carried;
    }

    /// <summary>Why each server-only library is, by library name.</summary>
    public IReadOnlyDictionary<string, string> Libraries { get; }

    /// <summary>Why each server-only assembly is, by assembly name.</summary>
    public IReadOnlyDictionary<string, string> Assemblies { get; }

    /// <summary>Each server reference a client reference brings, with the path from that client reference (<c>Helpers &gt; Backend</c>).</summary>
    public IReadOnlyList<(string Server, string Path)> Leaks { get; }

    /// <summary>The assemblies of the references marked <c>Aioros="Contract"</c>.</summary>
    public IReadOnlyCollection<string> Contracts { get; }

    /// <summary>The assemblies a reference marked <c>Aioros="Client"</c> brings, itself included, by assembly name.</summary>
    public IReadOnlyCollection<string> Clients { get; }

    /// <summary>The assemblies of the app's references the installed client keeps: packages and projects, not the framework's, and not the server's.</summary>
    public IReadOnlyCollection<string> References { get; }

    /// <summary>
    /// Each known server-only library (<see cref="ServerLibraries"/>) the installed client would carry, with the shortest
    /// path of references that brings it (<c>HelperLib &gt; Microsoft.EntityFrameworkCore.InMemory &gt; Microsoft.EntityFrameworkCore</c>),
    /// unless a reference marked <c>Aioros="Client"</c> brings it.
    /// </summary>
    public IReadOnlyList<(string Library, string Path)> Carried { get; }

    public static ServerClosure Parse(IEnumerable<string> lines)
    {
        var description = new Description();
        foreach (var line in lines)
        {
            description.Add(line.Trim().Split('|'));
        }

        var comparer = StringComparer.OrdinalIgnoreCase;
        var servers = description.Servers;
        var children = description.Children;
        var roots = new SortedSet<string>(children.TryGetValue(string.Empty, out var top) ? top : Enumerable.Empty<string>(), comparer);
        roots.UnionWith(description.References.Select(reference => reference.Library).Where(library => !description.Known.Contains(library)));
        roots.ExceptWith(servers);
        var client = Walk(roots, children, comparer);
        var server = new Dictionary<string, string>(comparer);
        foreach (var root in servers)
        {
            foreach (var reached in Walk([root], children, comparer).Keys.Where(reached => !server.ContainsKey(reached)))
            {
                server[reached] = root;
            }
        }

        var libraries = server
            .Where(pair => servers.Contains(pair.Key) || !client.ContainsKey(pair.Key))
            .ToDictionary(pair => pair.Key, pair => servers.Contains(pair.Key) ? $"declared in {pair.Key}, {Marked}" : $"from {pair.Key}, which only {pair.Value} brings, {Marked}", comparer);
        var assemblies = new Dictionary<string, string>(comparer);
        foreach (var (assembly, library) in description.References.Where(reference => libraries.ContainsKey(reference.Library) && !assemblies.ContainsKey(reference.Assembly)))
        {
            assemblies[assembly] = servers.Contains(library) ? libraries[library] : $"from {assembly}, which only {server[library]} brings, {Marked}";
        }

        var leaks = servers.Where(client.ContainsKey).Select(leaked => (leaked, Path(leaked, client))).ToList();
        var marked = Walk(description.Clients, children, comparer);
        var clients = new HashSet<string>(description.References.Where(reference => marked.ContainsKey(reference.Library)).Select(reference => reference.Assembly), comparer);
        clients.UnionWith(marked.Keys);
        var references = new HashSet<string>(description.References.Where(reference => !libraries.ContainsKey(reference.Library)).Select(reference => reference.Assembly), comparer);
        var carried = description.References
            .Where(reference => client.ContainsKey(reference.Library) && !libraries.ContainsKey(reference.Library) && !clients.Contains(reference.Assembly) && !clients.Contains(reference.Library))
            .Select(reference => (Library: ServerLibraries.Whole(reference.Assembly), Path: Path(reference.Library, client)))
            .Where(found => found.Library is not null)
            .GroupBy(found => found.Library ?? string.Empty, comparer)
            .Select(group => (group.Key, group.Select(found => found.Path).OrderBy(path => path.Split('>').Length).ThenBy(path => path, StringComparer.Ordinal).First()))
            .OrderBy(found => found.Key, StringComparer.Ordinal)
            .ToList();
        return new ServerClosure(libraries, assemblies, leaks, description.Contracts, clients, references, carried);
    }

    private static Dictionary<string, string?> Walk(IEnumerable<string> roots, Dictionary<string, SortedSet<string>> children, StringComparer comparer)
    {
        var parents = new Dictionary<string, string?>(comparer);
        var queue = new Queue<string>();
        foreach (var root in roots.Where(root => !parents.ContainsKey(root)))
        {
            parents[root] = null;
            queue.Enqueue(root);
        }

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!children.TryGetValue(current, out var next))
            {
                continue;
            }

            foreach (var child in next.Where(child => !parents.ContainsKey(child)))
            {
                parents[child] = current;
                queue.Enqueue(child);
            }
        }

        return parents;
    }

    private static string Path(string library, Dictionary<string, string?> parents)
    {
        var path = new List<string>();
        for (var current = (string?)library; current is not null; current = parents[current])
        {
            path.Insert(0, current);
        }

        return string.Join(" > ", path);
    }

    private sealed class Description
    {
        private static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;

        public List<(string Assembly, string Library)> References { get; } = [];

        public Dictionary<string, SortedSet<string>> Children { get; } = new(Comparer);

        public SortedSet<string> Servers { get; } = new(Comparer);

        public HashSet<string> Contracts { get; } = new(Comparer);

        public SortedSet<string> Clients { get; } = new(Comparer);

        public HashSet<string> Known { get; } = new(Comparer);

        public void Add(string[] fields)
        {
            switch (fields[0])
            {
                case "reference" when fields.Length >= 4 && fields[1].Length > 0:
                    Reference(fields[1], fields[2].Length > 0 ? fields[2] : fields[1], fields[3]);
                    break;
                case "edge" when fields.Length >= 3 && fields[2].Length > 0:
                    Edge(Name(fields[1]), Name(fields[2]));
                    break;
                case "server" when fields.Length >= 2 && fields[1].Length > 0:
                    Servers.Add(fields[1]);
                    break;
                case "client" when fields.Length >= 2 && fields[1].Length > 0:
                    Clients.Add(fields[1]);
                    break;
            }
        }

        private void Reference(string assembly, string library, string marker)
        {
            References.Add((assembly, library));
            if (string.Equals(marker, "Server", StringComparison.OrdinalIgnoreCase))
            {
                Servers.Add(library);
            }
            else if (string.Equals(marker, "Contract", StringComparison.OrdinalIgnoreCase))
            {
                Contracts.Add(assembly);
            }
            else if (string.Equals(marker, "Client", StringComparison.OrdinalIgnoreCase))
            {
                Clients.Add(library);
            }
        }

        private static string Name(string identity) => identity.Split('/')[0];

        private void Edge(string parent, string child)
        {
            if (!Children.TryGetValue(parent, out var set))
            {
                Children[parent] = set = new SortedSet<string>(Comparer);
            }

            set.Add(child);
            Known.Add(child);
        }
    }
}
