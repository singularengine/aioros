using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

internal sealed class PageLoader(INamedTypeSymbol type, ITypeSymbol? data, ITypeSymbol? key = null, int? seconds = null, LoaderCall? call = null, Location? location = null, INamedTypeSymbol? server = null)
{
    /// <summary>Where the loader is declared, when it is a client loader (<c>Page.Client.Loader.cs</c>), which runs where the app runs.</summary>
    public Location? Client { get; } = location;

    public bool Local => Client is not null;

    /// <summary>The server loader beside this client loader, which <c>AIOROS055</c> reports when the client loader's page is one the web never renders.</summary>
    public INamedTypeSymbol? Server { get; } = server;

    public PageLoader WithServer(INamedTypeSymbol server) => new(Type, Data, Key, Seconds, Call, Client, server);

    /// <summary>The loader's typed <c>Load</c> or <c>LoadAsync</c> and its binding, when it implements no loader interface.</summary>
    public LoaderCall? Call { get; } = call;

    /// <summary>The methods the loader runs through, whose access rules count with its class's: its typed <c>Load</c>, or its implementations of the loader interfaces.</summary>
    public IReadOnlyList<IMethodSymbol> Entries => Call is { } typed
        ? [typed.Method]
        : [.. Type.AllInterfaces
            .Where(contract => contract.ContainingNamespace?.ToDisplayString() == "Aioros.Pages" && contract.Name is "ILoader" or "IBatchLoader")
            .SelectMany(contract => contract.GetMembers().OfType<IMethodSymbol>())
            .Select(method => Type.FindImplementationForInterfaceMember(method))
            .OfType<IMethodSymbol>()
            .Distinct<IMethodSymbol>(SymbolEqualityComparer.Default)];

    /// <summary>The lifetime its <c>[Cached(seconds)]</c> declares, when it does and does not read the user.</summary>
    public int? Seconds { get; } = seconds;

    public INamedTypeSymbol Type { get; } = type;

    public ITypeSymbol? Data { get; } = data;

    /// <summary>The key type of a batch loader (<c>IBatchLoader&lt;TKey, TData&gt;</c>), which loads every item of a list at once.</summary>
    public ITypeSymbol? Key { get; } = key;

    public bool Batch => Key is not null;
}

internal static class PageLoaders
{
    private const string Suffix = ".Loader.cs";

    private static readonly HashSet<string> Deferred = new(StringComparer.Ordinal) { "System.Linq.IQueryable", "System.Linq.IQueryable`1", "System.Collections.Generic.IAsyncEnumerable`1" };

    public static Dictionary<string, PageLoader> Find(GeneratorOutput output, Compilation compilation, DataShapes shapes, Func<string, string> relative, ICollection<string> files)
    {
        var found = new Dictionary<string, PageLoader>(StringComparer.Ordinal);
        if (compilation.GetTypeByMetadataName("Aioros.Pages.ILoader`1") is not { } contract)
        {
            return found;
        }

        foreach (var (type, declared, key, location, methods) in Candidates(compilation, contract))
        {
            var path = relative(location!.SourceTree!.FilePath);
            var (file, client) = Target(path);
            var first = file is not null && found.TryGetValue(file, out var known) ? known : null;
            if (Problem(path, file, client, first, files) is { } problem)
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.MisplacedLoader, location, type.ToDisplayString(), problem));
                continue;
            }

            if (first is not null && !client)
            {
                found[file!] = first.WithServer(type);
            }
            else if (Called(output, type, methods, file!, location) is (true, var call))
            {
                CheckData(output, shapes, type, call?.Data ?? declared, location);
                var loader = new PageLoader(type, call?.Data ?? declared, key, Lifetime(output, compilation, type, location, call), call, client ? location : null);
                found[file!] = first is null ? loader : loader.WithServer(first.Type);
            }
        }

        return found;
    }

    private static string? Problem(string path, string? file, bool client, PageLoader? first, ICollection<string> files) =>
        file is null || !files.Contains(file)
            ? $"its file '{path}' is not named after a page, layout or view beside it ('Page.Loader.cs' next to 'Page.axaml', 'Layout.Loader.cs' next to 'Layout.axaml', 'Recent.Loader.cs' next to a view 'Recent.axaml' with an x:DataType)"
            : first is not null && first.Local == client ? $"'{file}' already has the loader '{first.Type.ToDisplayString()}'" : null;

    /// <summary>The file a loader's file sits beside (<c>Page.axaml</c> for <c>Page.Loader.cs</c> and <c>Page.Client.Loader.cs</c>), and whether it is a client loader.</summary>
    private static (string? File, bool Client) Target(string path)
    {
        var client = path.EndsWith(ClientBuild.ServerFiles.ClientLoader, StringComparison.OrdinalIgnoreCase);
        var suffix = client ? ClientBuild.ServerFiles.ClientLoader : Suffix;
        return (path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? path.Substring(0, path.Length - suffix.Length) + ".axaml" : null, client);
    }

    /// <summary>
    /// Reports <c>AIOROS054</c> at each client loader that does not sit beside a page the web never renders: a page served
    /// on the web, a layout or a view, which pages served on the web can share, would run it on the server. Beside such a
    /// page, a server loader as well is <c>AIOROS055</c>.
    /// </summary>
    public static void CheckClientLoaders(GeneratorOutput output, IReadOnlyDictionary<string, PageLoader> loaders, Func<string, string?> platforms, IEnumerable<string> layouts)
    {
        var shared = new HashSet<string>(layouts, StringComparer.Ordinal);
        foreach (var pair in loaders.Where(pair => pair.Value.Local).OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var (file, loader) = (pair.Key, pair.Value);
            var name = file.Substring(file.LastIndexOf('/') + 1);
            var rename = $"rename the file {name.Substring(0, name.Length - ".axaml".Length) + Suffix} to load its data on the server";
            var (problem, remedy) = platforms(file) is { } declared
                ? (declared.Length > 0 && !declared.Contains("PagePlatforms.Web") ? null : $"'{file}' is also rendered on the web", "mark the page a:Page.Platforms=\"Desktop\", or " + rename)
                : (shared.Contains(file) ? $"'{file}' is a layout, which pages served on the web can share" : $"'{file}' is a view, which pages served on the web can show", rename);
            if (problem is not null)
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.ClientLoaderOnTheWeb, loader.Client, loader.Type.ToDisplayString(), problem, remedy));
            }
            else if (loader.Server is { } server)
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.ClientAndServerLoader, server.Locations.FirstOrDefault(place => place.IsInSource), file, loader.Type.ToDisplayString(), server.ToDisplayString()));
            }
        }
    }

    /// <summary>
    /// Reports <c>AIOROS057</c> at the server loader of a page the web never renders when neither it, the page's model nor
    /// its layouts' loaders and models say who may read it, inherited and derived attributes included: the web shows a stand-in, but <c>/_data</c> still runs the
    /// loader for the installed client, and for anyone else, as <c>AIOROS046</c> reports for a server function.
    /// </summary>
    public static void CheckOpenLoader(GeneratorOutput output, Compilation compilation, string page, string? platforms, PageLoader? loader, IEnumerable<ISymbol?> guards)
    {
        if (platforms is { Length: > 0 } && !platforms.Contains("PagePlatforms.Web") && loader is { Local: false }
            && !guards.Append(loader.Type).Concat(loader.Entries).Any(symbol => Access.AccessAttributes.Any(symbol, compilation)))
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.OpenNativeLoader, loader.Type.Locations.FirstOrDefault(place => place.IsInSource), loader.Type.ToDisplayString(), page));
        }
    }

    /// <summary>Binds a loader found by convention, reporting <c>AIOROS025</c> when it cannot be called; an interface loader needs no binding.</summary>
    private static (bool Bound, LoaderCall? Call) Called(GeneratorOutput output, INamedTypeSymbol type, IMethodSymbol[]? methods, string file, Location? location)
    {
        if (methods is null)
        {
            return (true, null);
        }

        var (call, problem, at) = LoaderCalls.Bind(type, methods, file);
        if (problem is not null)
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnboundLoader, at ?? location, type.ToDisplayString(), problem));
        }

        return (call is not null, call);
    }

    private static void CheckData(GeneratorOutput output, DataShapes shapes, INamedTypeSymbol type, ITypeSymbol? data, Location? location)
    {
        if (data is not null && Lazy(data) is { } lazy)
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.DeferredData, location, type.ToDisplayString(), data.ToDisplayString(), lazy));
        }
        else if (data is not null && shapes.Problem(data) is { } unreadable)
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnreadableData, location, type.ToDisplayString(), data.ToDisplayString(), unreadable));
        }
    }

    /// <summary>
    /// The project's loaders: classes implementing a loader interface, and classes in a <c>.Loader.cs</c> file with a public
    /// <c>Load</c> or <c>LoadAsync</c> (their methods given), whose data the binding reads from the method's result.
    /// </summary>
    private static IEnumerable<(INamedTypeSymbol Type, ITypeSymbol? Data, ITypeSymbol? Key, Location? Location, IMethodSymbol[]? Methods)> Candidates(Compilation compilation, INamedTypeSymbol contract)
    {
        var dataless = compilation.GetTypeByMetadataName("Aioros.Pages.ILoader");
        var batch = compilation.GetTypeByMetadataName("Aioros.Pages.IBatchLoader`2");
        return Types(compilation.Assembly.GlobalNamespace)
            .Where(type => type.TypeKind == TypeKind.Class && (type.IsStatic || !type.IsAbstract) && !type.IsGenericType)
            .Select(type => (Type: type, Many: type.AllInterfaces.FirstOrDefault(face => batch is not null && SymbolEqualityComparer.Default.Equals(face.OriginalDefinition, batch))))
            .Select(candidate => (candidate.Type, Data: candidate.Many?.TypeArguments[1] ?? candidate.Type.AllInterfaces.FirstOrDefault(face => SymbolEqualityComparer.Default.Equals(face.OriginalDefinition, contract))?.TypeArguments[0], Key: candidate.Many?.TypeArguments[0], Location: candidate.Type.Locations.FirstOrDefault(location => location.IsInSource)))
            .Where(candidate => candidate.Location is not null)
            .Select(candidate => (candidate.Type, candidate.Data, candidate.Key, candidate.Location, Interface: candidate.Data is not null || candidate.Type.AllInterfaces.Any(face => SymbolEqualityComparer.Default.Equals(face, dataless))))
            .Select(candidate => (candidate.Type, candidate.Data, candidate.Key, candidate.Location, Methods: candidate.Interface ? null : Convention(candidate.Type, candidate.Location!), candidate.Interface))
            .Where(candidate => candidate.Interface || candidate.Methods is not null)
            .Select(candidate => (candidate.Type, candidate.Data, candidate.Key, candidate.Location, candidate.Methods))
            .OrderBy(candidate => candidate.Location!.SourceTree!.FilePath, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Location!.SourceSpan.Start);
    }

    private static IMethodSymbol[]? Convention(INamedTypeSymbol type, Location location) =>
        location.SourceTree!.FilePath.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase) && LoaderCalls.Methods(type) is { Length: > 0 } methods ? methods : null;

    /// <summary>
    /// The seconds a loader's <c>[Cached]</c> declares; none without it, and none, with <c>AIOROS024</c>, for a loader that
    /// reads <c>PageRequest.User</c> or takes the request in its constructor, since its page would depend on the user.
    /// </summary>
    private static int? Lifetime(GeneratorOutput output, Compilation compilation, INamedTypeSymbol type, Location? location, LoaderCall? call)
    {
        var cached = type.GetAttributes().FirstOrDefault(data => data.AttributeClass?.ToDisplayString() == "Aioros.Functions.CachedAttribute");
        if (cached?.ConstructorArguments.FirstOrDefault().Value is not int seconds)
        {
            return null;
        }

        var reads = Functions.RequestReads.Taken(type) is { } taken ? "takes '" + taken + "'"
            : call is { TakesUser: true } ? "takes the user ('" + LoaderCalls.User + "')"
            : Reads(compilation, type, output.CancellationToken) is { } read ? "reads 'PageRequest." + read + "'" : null;
        if (reads is null)
        {
            return seconds;
        }

        output.ReportDiagnostic(Diagnostic.Create(Diagnostics.CachedUserData, cached.ApplicationSyntaxReference?.GetSyntax(output.CancellationToken).GetLocation() ?? location, $"The loader '{type.ToDisplayString()}' is marked '[Cached]' but {reads}, so its data depends on the user and its page is never cached; remove '[Cached]'"));
        return null;
    }

    /// <summary>What of the visitor's a loader reads from its request (<c>User</c> or <c>Cookies</c>), or nothing.</summary>
    private static string? Reads(Compilation compilation, INamedTypeSymbol type, System.Threading.CancellationToken cancellationToken) =>
        type.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(cancellationToken)).SelectMany(syntax =>
        {
            var model = compilation.GetSemanticModel(syntax.SyntaxTree);
            return syntax.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.IdentifierNameSyntax>()
                .Where(name => name.Identifier.ValueText is "User" or "Cookies")
                .Where(name => model.GetSymbolInfo(name, cancellationToken).Symbol is IPropertySymbol { ContainingType: { } owner } && owner.ToDisplayString() == "Aioros.Pages.PageRequest")
                .Select(name => name.Identifier.ValueText);
        }).FirstOrDefault();

    public static HashSet<ITypeSymbol> DataTypes(IEnumerable<PageLoader> loaders) =>
        new(loaders.Where(loader => loader.Data is not null).Select(loader => loader.Data!), SymbolEqualityComparer.Default);

    /// <summary>Checks each page, layout and view against its loader and the data the project's loaders return.</summary>
    public static void Check(GeneratorOutput output, Compilation compilation, IEnumerable<(Location At, string File, INamedTypeSymbol? Model, PageLoader? Loader)> files, IEnumerable<PageLoader> loaders)
    {
        var data = DataTypes(loaders);
        var commands = new NavigatingCommands(compilation, output.CancellationToken);
        foreach (var (at, file, model, loader) in files)
        {
            Check(output, at, file, model, loader, data, commands);
        }
    }

    private static void Check(GeneratorOutput output, Location at, string file, INamedTypeSymbol? model, PageLoader? loader, HashSet<ITypeSymbol> data, NavigatingCommands commands)
    {
        var parameters = Constructor(model)?.Parameters ?? [];
        foreach (var parameter in parameters.Where(parameter => data.Contains(parameter.Type) && !SymbolEqualityComparer.Default.Equals(parameter.Type, loader?.Data)))
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.DataWithoutLoader, at, file, model!.ToDisplayString(), parameter.Type.ToDisplayString()));
        }

        if (loader?.Data is not { } loaded)
        {
            return;
        }

        if (!parameters.Any(parameter => SymbolEqualityComparer.Default.Equals(parameter.Type, loaded)))
        {
            var reason = model is null ? "the file declares no view model (x:DataType) to take" : $"the view model '{model.ToDisplayString()}' does not take in its public constructor";
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.LoaderDataNotTaken, at, file, loader.Type.ToDisplayString(), loaded.ToDisplayString(), reason));
            return;
        }

        var (receive, problem) = Receiver(model, loaded);
        if (problem is not null)
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.AmbiguousReceive, at, file, model!.ToDisplayString(), loaded.ToDisplayString(), problem));
        }
        else if (receive is null && Held(model!).Any(type => Members(type).Any(IsCommand) && Members(type).Any(IsState) && !commands.AllNavigate(Members(type).Where(IsCommand))))
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.LostAfterCommand, model!.Locations.FirstOrDefault(location => location.IsInSource) ?? at, file, model.ToDisplayString(), loaded.ToDisplayString()));
        }
    }

    /// <summary>
    /// The view model and the app's view models it holds in its public properties, one or a list of them, two levels
    /// down: created again with it after a command, they lose what their own commands set as it does.
    /// </summary>
    private static HashSet<INamedTypeSymbol> Held(INamedTypeSymbol model)
    {
        var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default) { model };
        var level = new List<INamedTypeSymbol> { model };
        for (var depth = 0; depth < 2; depth++)
        {
            level = [.. level.SelectMany(type => Members(type).OfType<IPropertySymbol>())
                .Where(static property => property is { DeclaredAccessibility: Accessibility.Public, IsStatic: false })
                .Select(static property => Item(property.Type))
                .OfType<INamedTypeSymbol>()
                .Where(type => type.TypeKind == TypeKind.Class && type.Locations.Any(static location => location.IsInSource) && seen.Add(type))];
        }

        return seen;
    }

    private static ITypeSymbol? Item(ITypeSymbol type) =>
        type.SpecialType == SpecialType.System_String ? null
        : new[] { type }.Concat(type.AllInterfaces).OfType<INamedTypeSymbol>().FirstOrDefault(static candidate => candidate.IsGenericType && candidate.ConstructedFrom.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T) is { } list ? list.TypeArguments[0]
        : type;

    private static IEnumerable<ISymbol> Members(INamedTypeSymbol model) => Hierarchy(model).SelectMany(type => type.GetMembers());

    private static bool IsCommand(ISymbol member) => member switch
    {
        IPropertySymbol property => property.DeclaredAccessibility == Accessibility.Public && IsCommandType(property.Type),
        IMethodSymbol method => Marked(method, "CommunityToolkit.Mvvm.Input.RelayCommandAttribute"),
        _ => false,
    };

    private static bool IsState(ISymbol member) =>
        member is IPropertySymbol { DeclaredAccessibility: Accessibility.Public, SetMethod.DeclaredAccessibility: Accessibility.Public, IsStatic: false }
        || Marked(member, "CommunityToolkit.Mvvm.ComponentModel.ObservablePropertyAttribute");

    private static bool Marked(ISymbol member, string attribute) => member.GetAttributes().Any(data => data.AttributeClass?.ToDisplayString() == attribute);

    private static bool IsCommandType(ITypeSymbol type) =>
        new[] { type }.Concat(type.AllInterfaces).Any(candidate => candidate.Name == "ICommand" && candidate.ContainingNamespace?.ToDisplayString() == "System.Windows.Input");

    public static (IMethodSymbol? Method, string? Problem) Receiver(INamedTypeSymbol? model, ITypeSymbol data)
    {
        if (model is null)
        {
            return (null, null);
        }

        var candidates = Hierarchy(model)
            .SelectMany(type => type.GetMembers().OfType<IMethodSymbol>())
            .Where(method => !method.IsOverride && ReceiveName(method) && method.Parameters.Length > 0 && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, data))
            .Where(method => SymbolEqualityComparer.Default.Equals(method.ContainingType, model) || method.DeclaredAccessibility == Accessibility.Public || method.MethodKind == MethodKind.ExplicitInterfaceImplementation)
            .ToList();
        if (candidates.Select(Unfit).FirstOrDefault(reason => reason is not null) is { } unfit)
        {
            return (null, unfit);
        }

        return candidates.Count switch
        {
            0 => (null, null),
            1 => (candidates[0], null),
            _ => (null, "it has two methods that take it (" + string.Join(" and ", candidates.Select(method => "'" + method.ToDisplayString() + "'")) + "); keep one"),
        };
    }

    private static bool ReceiveName(IMethodSymbol method) =>
        method.MethodKind == MethodKind.ExplicitInterfaceImplementation
            ? method.ExplicitInterfaceImplementations.Any(implemented => implemented.Name == "Receive")
            : method.MethodKind == MethodKind.Ordinary && method.Name == "Receive";

    private static string? Unfit(IMethodSymbol method)
    {
        var reason = method.MethodKind == MethodKind.ExplicitInterfaceImplementation ? null
            : method.DeclaredAccessibility != Accessibility.Public ? "is not public"
            : method.IsStatic ? "is static"
            : null;
        reason ??= !method.ReturnsVoid ? "returns '" + method.ReturnType.ToDisplayString() + "' instead of void"
            : method.Parameters.Length != 1 ? "takes more parameters than the data"
            : method.IsGenericMethod ? "is generic"
            : null;
        return reason is null ? null : "its method '" + method.ToDisplayString() + "' " + reason + "; a view model takes new data through a public 'void Receive(" + method.Parameters[0].Type.ToDisplayString() + ")'";
    }

    private static IEnumerable<INamedTypeSymbol> Hierarchy(INamedTypeSymbol type)
    {
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            yield return current;
        }
    }

    private static string? Lazy(ITypeSymbol data)
    {
        if (IsDeferred(data))
        {
            return string.Empty;
        }

        var member = data.GetMembers()
            .Where(candidate => candidate.DeclaredAccessibility == Accessibility.Public && !candidate.IsStatic)
            .Select(candidate => candidate switch
            {
                IPropertySymbol property => (Kind: "property", candidate.Name, Type: property.Type),
                IFieldSymbol field => (Kind: "field", candidate.Name, Type: field.Type),
                _ => (Kind: string.Empty, candidate.Name, Type: (ITypeSymbol?)null),
            })
            .FirstOrDefault(candidate => candidate.Type is not null && IsDeferred(candidate.Type));
        return member.Type is null ? null : $", whose {member.Kind} '{member.Name}' is '{member.Type.ToDisplayString()}'";
    }

    private static bool IsDeferred(ITypeSymbol type) =>
        new[] { type }.Concat(type.AllInterfaces).Any(candidate => Deferred.Contains(candidate.OriginalDefinition.ContainingNamespace?.ToDisplayString() + "." + candidate.OriginalDefinition.MetadataName));

    public static IMethodSymbol? Constructor(INamedTypeSymbol? type) =>
        type is null || type.IsAbstract
            ? null
            : type.InstanceConstructors
                .Where(candidate => candidate.DeclaredAccessibility == Accessibility.Public)
                .OrderByDescending(candidate => candidate.Parameters.Length)
                .FirstOrDefault();

    public static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol space) =>
        space.GetTypeMembers().SelectMany(Nested).Concat(space.GetNamespaceMembers().SelectMany(Types));

    private static IEnumerable<INamedTypeSymbol> Nested(INamedTypeSymbol type) => new[] { type }.Concat(type.GetTypeMembers().SelectMany(Nested));
}
