using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Aioros.Generators.ClientBuild;

/// <summary>
/// What a client build leaves out, as one compilation sees it: the types and members declared only in server files, and
/// the assemblies only the server references bring, which MSBuild describes in an additional file marked
/// <c>AiorosBoundary</c> (<see cref="ServerClosure"/>).
/// </summary>
internal sealed class ServerBoundary
{
    private const string Metadata = "build_metadata.AdditionalFiles.AiorosBoundary";

    private readonly IAssemblySymbol _source;

    private ServerBoundary(IAssemblySymbol source, string directory, ServerClosure closure, bool serverFiles)
    {
        _source = source;
        Directory = directory;
        Closure = closure;
        Active = serverFiles || closure.Assemblies.Count > 0;
    }

    public string Directory { get; }

    public ServerClosure Closure { get; }

    /// <summary>Whether the compilation has server files or server-only assemblies at all.</summary>
    public bool Active { get; }

    public static ServerBoundary Read(Compilation compilation, AnalyzerOptions options, CancellationToken cancellationToken)
    {
        var directory = options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.MSBuildProjectDirectory", out var value) ? value : string.Empty;
        var lines = options.AdditionalFiles
            .Where(file => options.AnalyzerConfigOptionsProvider.GetOptions(file).TryGetValue(Metadata, out var marked) && string.Equals(marked, "true", StringComparison.OrdinalIgnoreCase))
            .SelectMany(file => file.GetText(cancellationToken)?.Lines.Select(line => line.ToString()) ?? []);
        return new ServerBoundary(compilation.Assembly, directory, ServerClosure.Parse(lines), compilation.SyntaxTrees.Any(tree => ServerFiles.Contains(tree.FilePath, directory)));
    }

    public bool IsServerFile(SyntaxTree tree) => ServerFiles.Contains(tree.FilePath, Directory);

    /// <summary>The server-only type or member <paramref name="symbol"/> names, with why it is server-only; null for client code.</summary>
    public (string Name, string Why)? Find(ISymbol symbol) => symbol switch
    {
        ITypeSymbol type => Find(type),
        IMethodSymbol { MethodKind: MethodKind.Ordinary or MethodKind.ReducedExtension or MethodKind.Constructor or MethodKind.PropertyGet or MethodKind.PropertySet } method =>
            Member(method.ReducedFrom ?? method, method.MethodKind == MethodKind.Constructor ? null : method.Name),
        IPropertySymbol or IFieldSymbol or IEventSymbol => Member(symbol, symbol.Name),
        _ => null,
    };

    public (string Name, string Why)? Find(ITypeSymbol type)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                return Find(array.ElementType);
            case IPointerTypeSymbol pointer:
                return Find(pointer.PointedAtType);
            case INamedTypeSymbol named:
                if ((Own(named.OriginalDefinition) ?? Assembly(named)) is { } why)
                {
                    return (named.Name, why);
                }

                if (named.ContainingType is { } containing && Find(containing) is { } outer)
                {
                    return outer;
                }

                foreach (var argument in named.TypeArguments)
                {
                    if (Find(argument) is { } found)
                    {
                        return found;
                    }
                }

                return null;
            default:
                return null;
        }
    }

    private (string Name, string Why)? Member(ISymbol member, string? name)
    {
        var containing = member.ContainingType;
        if (Own(member) is { } why && containing is not null)
        {
            return (name is null ? containing.Name : containing.Name + "." + name, why);
        }

        return containing is null ? null : Find(containing);
    }

    private string? Own(ISymbol symbol)
    {
        if (!SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, _source) || symbol.DeclaringSyntaxReferences.Length == 0)
        {
            return null;
        }

        var trees = symbol.DeclaringSyntaxReferences.Select(reference => reference.SyntaxTree).ToList();
        return trees.All(IsServerFile) ? $"declared in {Relative(trees[0].FilePath)}, a server file" : null;
    }

    private string? Assembly(ISymbol symbol) =>
        symbol.ContainingAssembly is { } assembly && Closure.Assemblies.TryGetValue(assembly.Identity.Name, out var why) ? why : null;

    public string Relative(string path)
    {
        var relative = Directory.Length > 0 && path.StartsWith(Directory, StringComparison.Ordinal) ? path.Substring(Directory.Length).TrimStart('/', '\\') : path;
        return relative.Replace('\\', '/');
    }

    /// <summary>
    /// The entities the server's databases map: the <c>T</c> of every <c>DbSet&lt;T&gt;</c> property of an EF Core
    /// <c>DbContext</c> declared in a server file or a server-only assembly, with the context that maps it. Entities mapped
    /// only through <c>modelBuilder.Entity&lt;T&gt;()</c> are not found: that would mean reading the model's code.
    /// </summary>
    public ImmutableDictionary<ITypeSymbol, string> Entities(Compilation compilation, CancellationToken cancellationToken)
    {
        if (compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.DbContext") is not { } context
            || compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.DbSet`1") is not { } set)
        {
            return ImmutableDictionary<ITypeSymbol, string>.Empty;
        }

        var contexts = new List<INamedTypeSymbol>();
        foreach (var tree in compilation.SyntaxTrees.Where(IsServerFile))
        {
            var model = compilation.GetSemanticModel(tree);
            contexts.AddRange(tree.GetRoot(cancellationToken).DescendantNodes()
                .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>()
                .Select(declaration => model.GetDeclaredSymbol(declaration, cancellationToken))
                .OfType<INamedTypeSymbol>());
        }

        foreach (var assembly in compilation.References.Select(compilation.GetAssemblyOrModuleSymbol).OfType<IAssemblySymbol>()
            .Where(assembly => Closure.Assemblies.ContainsKey(assembly.Identity.Name)))
        {
            contexts.AddRange(Types(assembly.GlobalNamespace));
        }

        var entities = ImmutableDictionary.CreateBuilder<ITypeSymbol, string>(SymbolEqualityComparer.Default);
        foreach (var candidate in contexts.Where(candidate => Derives(candidate, context)))
        {
            foreach (var property in candidate.GetMembers().OfType<IPropertySymbol>())
            {
                if (property.Type is INamedTypeSymbol { TypeArguments.Length: 1 } mapped
                    && SymbolEqualityComparer.Default.Equals(mapped.OriginalDefinition, set)
                    && !entities.ContainsKey(mapped.TypeArguments[0]))
                {
                    entities[mapped.TypeArguments[0]] = candidate.Name;
                }
            }
        }

        return entities.ToImmutable();
    }

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol space) =>
        space.GetTypeMembers().Concat(space.GetNamespaceMembers().SelectMany(Types));

    private static bool Derives(INamedTypeSymbol type, INamedTypeSymbol baseType)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType))
            {
                return true;
            }
        }

        return false;
    }
}
