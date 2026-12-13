using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Aioros.Generators.ClientBuild;

namespace Aioros.BuildTasks.ClientLeaks;

/// <summary>
/// What of the server reached a published client: a library only the server references bring, listed in its
/// <c>*.deps.json</c> or published as an assembly, and a type compiled from a server file into the app's assembly, read
/// from its portable PDB's sequence points with System.Reflection.Metadata, or a server file among those it compiled.
/// </summary>
internal static class PublishedClient
{
    private static readonly Regex Library = new("\"(?<name>[^\"/]+)/[^\"]+\"\\s*:\\s*\\{\\s*\"type\"\\s*:\\s*\"(project|package|reference)\"", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));

    /// <summary>The leaks found, one message each, in a stable order.</summary>
    public static IReadOnlyList<string> Leaks(string publish, string app, string? symbols, IReadOnlyCollection<string> compiled, string project, ServerClosure closure)
    {
        var found = new SortedDictionary<string, SortedSet<string>>(StringComparer.OrdinalIgnoreCase);
        void Add(string library, string evidence)
        {
            if (!found.TryGetValue(library, out var set))
            {
                found[library] = set = new SortedSet<string>(StringComparer.Ordinal);
            }

            set.Add(evidence);
        }

        foreach (var deps in Directory.GetFiles(publish, "*.deps.json"))
        {
            using var text = new StreamReader(File.OpenRead(deps));
            foreach (Match match in Library.Matches(text.ReadToEnd()))
            {
                if (closure.Libraries.ContainsKey(match.Groups["name"].Value))
                {
                    Add(match.Groups["name"].Value, "listed in " + Path.GetFileName(deps));
                }
            }
        }

        foreach (var (name, references) in Assemblies(publish))
        {
            if (closure.Libraries.ContainsKey(name))
            {
                Add(name, name + ".dll");
            }

            foreach (var reference in references.Where(closure.Libraries.ContainsKey))
            {
                Add(reference, "referenced by " + name + ".dll");
            }
        }

        var leaks = closure.Leaks.ToDictionary(leak => leak.Server, leak => leak.Path, StringComparer.OrdinalIgnoreCase);
        var messages = found.Select(pair => Message(pair.Key, string.Join(", ", pair.Value), closure.Libraries[pair.Key], leaks.TryGetValue(pair.Key, out var path) ? path : null)).ToList();
        messages.AddRange(ServerTypes(app, symbols, compiled, project));
        return messages;
    }

    private static string Message(string library, string evidence, string why, string? path)
    {
        if (path is null)
        {
            return $"'{library}' is in the client installer ({evidence}), but it is server-only ({why}); the installed client is built without the server's references, so remove what brings it into the client, or mark that reference Aioros=\"Server\" too.";
        }

        var client = path.Split(' ')[0];
        return $"'{library}' is in the client installer ({evidence}), but it is server-only ({why}): the client reference '{client}' brings it ({path}). Mark '{client}' Aioros=\"Server\" too, or remove its dependency on '{library}', so the installed client is built without it.";
    }

    private static IEnumerable<(string Name, string[] References)> Assemblies(string publish)
    {
        foreach (var file in Directory.GetFiles(publish, "*.dll", SearchOption.AllDirectories).OrderBy(file => file, StringComparer.Ordinal))
        {
            using var stream = File.OpenRead(file);
            using var image = new PEReader(stream);
            if (!image.HasMetadata)
            {
                continue;
            }

            var reader = image.GetMetadataReader();
            if (!reader.IsAssembly)
            {
                continue;
            }

            yield return (reader.GetString(reader.GetAssemblyDefinition().Name), reader.AssemblyReferences.Select(handle => reader.GetString(reader.GetAssemblyReference(handle).Name)).ToArray());
        }
    }

    private static List<string> ServerTypes(string app, string? symbols, IReadOnlyCollection<string> compiled, string project)
    {
        var assembly = Path.GetFileName(app);
        var types = new SortedDictionary<string, string>(StringComparer.Ordinal);
        using (var stream = File.OpenRead(app))
        using (var image = new PEReader(stream))
        {
            var embedded = image.ReadDebugDirectory().FirstOrDefault(entry => entry.Type == DebugDirectoryEntryType.EmbeddedPortablePdb);
            using var provider = embedded.DataSize > 0
                ? image.ReadEmbeddedPortablePdbDebugDirectoryData(embedded)
                : symbols is not null && File.Exists(symbols) ? MetadataReaderProvider.FromPortablePdbStream(File.OpenRead(symbols)) : null;
            if (provider is not null)
            {
                var metadata = image.GetMetadataReader();
                var pdb = provider.GetMetadataReader();
                foreach (var handle in metadata.TypeDefinitions)
                {
                    foreach (var document in Documents(metadata, pdb, handle).Select(document => Relative(pdb.GetString(pdb.GetDocument(document).Name), project)).Where(file => ServerFiles.Contains(file, string.Empty)))
                    {
                        types[Name(metadata, handle)] = document;
                    }
                }
            }
        }

        var files = new HashSet<string>(types.Values, StringComparer.Ordinal);
        return types.Select(pair => $"'{pair.Key}', compiled from the server file {pair.Value}, is in the client installer's {assembly}; a client build leaves server files out, so remove what adds it back to the compilation, or move what the client needs into client code.")
            .Concat(compiled.Select(file => Relative(file, project)).Where(file => ServerFiles.Contains(file, string.Empty) && !files.Contains(file)).OrderBy(file => file, StringComparer.Ordinal)
                .Select(file => $"The server file {file} was compiled into the client installer's {assembly}; a client build leaves server files out, so remove what adds it back to the compilation, or move what the client needs into client code."))
            .ToList();
    }

    private static IEnumerable<DocumentHandle> Documents(MetadataReader metadata, MetadataReader pdb, TypeDefinitionHandle type) =>
        metadata.GetTypeDefinition(type).GetMethods()
            .Select(method => pdb.GetMethodDebugInformation(method.ToDebugInformationHandle()).Document)
            .Where(document => !document.IsNil);

    private static string Name(MetadataReader reader, TypeDefinitionHandle handle)
    {
        var type = reader.GetTypeDefinition(handle);
        var name = reader.GetString(type.Name);
        var declaring = type.GetDeclaringType();
        return !declaring.IsNil ? Name(reader, declaring) + "+" + name
            : reader.GetString(type.Namespace) is { Length: > 0 } space ? space + "." + name
            : name;
    }

    private static string Relative(string file, string project)
    {
        var full = Path.GetFullPath(file);
        var root = Path.GetFullPath(project).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return (full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length) : full).Replace('\\', '/');
    }
}
