using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// The codecs of values the web carries by what the build knows of their types beyond their own members: a value of an
/// abstract class or an interface, written after the name of its concrete type among the types the build sees derive
/// from it (the discriminator System.Text.Json's <c>[JsonDerivedType]</c> names, found in the compilation instead of in
/// attributes), and a positional record holding behavior (a command, a delegate), whose data is carried and whose
/// behavior is taken from the record the model built again, as the model's own code copies it (<c>choice with { … }</c>).
/// Both read a value from the one the model holds now (<c>W{Id}</c>, <c>KeptRebuild</c>).
/// </summary>
internal static class CarriedVariants
{
    private const string Values = "global::Aioros.Pages.KeptValues";

    private const string Command = "System.Windows.Input.ICommand";

    /// <summary>Whether a type is behavior rather than state: a delegate, or a command.</summary>
    public static bool Behavior(ITypeSymbol type) =>
        type.TypeKind == TypeKind.Delegate || type.ToDisplayString() == Command || type.AllInterfaces.Any(static face => face.ToDisplayString() == Command);

    /// <summary>
    /// A positional record of carried data and behavior: its data's texts, read back into a copy of the record the model
    /// holds now (<c>current with { … }</c>), which keeps its behavior; nothing, with why, when a behavior member cannot be
    /// kept so or a data member cannot be written back.
    /// </summary>
    public static CarriedCodec? Lent(CarriedCode code, Compilation compilation, INamedTypeSymbol record, List<(string Name, CarriedCodec Codec)> data, List<(string Name, ITypeSymbol Type)> behavior, out string why)
    {
        why = "its field '" + behavior[0].Name + "' cannot be carried: " + Kind(behavior[0].Type);
        if (record.IsValueType || data.Exists(field => record.GetMembers(field.Name).OfType<IPropertySymbol>().FirstOrDefault() is not { SetMethod.IsInitOnly: true }))
        {
            return null;
        }

        if (record.DeclaringSyntaxReferences.Length == 0 || !compilation.ContainsSyntaxTree(record.DeclaringSyntaxReferences[0].SyntaxTree))
        {
            why += ", and the record is declared outside the app, whose code the build cannot read to tell where its behavior comes from";
            return null;
        }

        if (Rebuilt(compilation, record, behavior) is { } where)
        {
            why += ", and " + where + ", so the model built anew would not hold it";
            return null;
        }

        why = string.Empty;
        var codec = new CarriedCodec(code.Next(), CarriedCode.Name(record)) { Rebuild = true };
        var count = data.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        code.Add("internal static string C" + codec.Id + "(" + codec.Type + " v) => v == null ? null : " + Values + ".Join(new string[] { " + string.Join(", ", data.Select(static field => "C" + field.Codec.Id + "(v." + field.Name + ")")) + " });");
        code.Add("internal static bool W" + codec.Id + "(" + codec.Type + " c, string s, out " + codec.Type + " v) { v = null; if (s == null) return true; if (c == null || !" + Values + ".TrySplit(s, out var p) || p.Length != " + count + ") return false; "
            + string.Concat(data.Select(static (field, index) => "if (!P" + field.Codec.Id + "(p[" + index + "], out var a" + index + ")) return false; "))
            + "v = c with { " + string.Join(", ", data.Select(static (field, index) => field.Name + " = a" + index)) + " }; return true; }");
        code.Add("internal static bool P" + codec.Id + "(string s, out " + codec.Type + " v) { v = null; return s == null; }");
        return codec;
    }

    /// <summary>
    /// A value of an abstract class or an interface: the name of its concrete type and that type's text, read back into the
    /// instance the model holds when it is of that type, or into a new one; nothing, with why, when a concrete type the
    /// build sees cannot be carried, or when it sees none.
    /// </summary>
    public static CarriedCodec? Derived(CarriedCode code, Compilation compilation, INamedTypeSymbol named, Func<IAssemblySymbol, bool> built, out string why)
    {
        var what = named.TypeKind == TypeKind.Interface ? "an interface" : "an abstract class";
        var read = named.ContainingAssembly is not { } declaring || SymbolEqualityComparer.Default.Equals(declaring, compilation.Assembly) || built(declaring);
        var concrete = Concrete(compilation, read ? named.ContainingAssembly : null, named).ToList();
        if (concrete.Find(static type => type.IsGenericType) is { } generic)
        {
            why = "it is " + what + " whose concrete type '" + generic.ToDisplayString() + "' is generic, so the web cannot tell which type to create";
            return null;
        }

        if (concrete.Find(static type => type.TypeKind != TypeKind.Class) is { } value)
        {
            why = "it is " + what + " that the struct '" + value.ToDisplayString() + "' implements, which the web cannot fill in place";
            return null;
        }

        if (concrete.Count == 0)
        {
            why = read
                ? "it is " + what + " no concrete type of this build derives from, so the web cannot tell which type to create"
                : "it is " + what + " of '" + named.ContainingAssembly!.Name + "', whose concrete types the build does not read, and none of the app's derives from it";
            return null;
        }

        var codecs = new List<(INamedTypeSymbol Type, CarriedCodec Codec, string Name)>();
        foreach (var type in concrete.OrderByDescending(Depth).ThenBy(static type => type.ToDisplayString(), StringComparer.Ordinal))
        {
            if (code.Of(type, null, out var reason) is not { } codec)
            {
                why = "it is " + what + " whose concrete type '" + type.ToDisplayString() + "' cannot be carried: " + reason;
                return null;
            }

            codecs.Add((type, codec, concrete.Count(other => other.Name == type.Name) > 1 ? type.ToDisplayString() : type.Name));
        }

        why = string.Empty;
        return Emit(code, named, codecs);
    }

    /// <summary>
    /// Where the app's code builds a record with other behavior than the model built it with: a record created outside a
    /// constructor or a member's initializer, or a copy (<c>with</c>) that sets one of its behavior members; nothing when
    /// every record its code holds takes its behavior from one its constructor built.
    /// </summary>
    private static string? Rebuilt(Compilation compilation, INamedTypeSymbol record, List<(string Name, ITypeSymbol Type)> behavior)
    {
        foreach (var tree in compilation.SyntaxTrees)
        {
            var root = tree.GetRoot();
            var creations = root.DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>().Where(static creation => !Constructing(creation)).ToList();
            var copies = root.DescendantNodes().OfType<WithExpressionSyntax>()
                .Where(copy => copy.Initializer.Expressions.OfType<AssignmentExpressionSyntax>().Any(set => set.Left is IdentifierNameSyntax { Identifier.ValueText: var name } && behavior.Exists(field => field.Name == name))).ToList();
            if (creations.Count == 0 && copies.Count == 0)
            {
                continue;
            }

            var semantic = compilation.GetSemanticModel(tree);
            if (creations.Find(creation => SymbolEqualityComparer.Default.Equals(semantic.GetTypeInfo(creation).Type, record)) is { } created)
            {
                return "the app creates it outside a constructor (line " + Line(created) + " of " + System.IO.Path.GetFileName(tree.FilePath) + ")";
            }

            if (copies.Find(copy => SymbolEqualityComparer.Default.Equals(semantic.GetTypeInfo(copy).Type, record)) is { } copied)
            {
                return "the app sets its behavior in a copy (line " + Line(copied) + " of " + System.IO.Path.GetFileName(tree.FilePath) + ")";
            }
        }

        return null;
    }

    private static string Line(SyntaxNode node) =>
        (node.GetLocation().GetLineSpan().StartLinePosition.Line + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static bool Constructing(SyntaxNode node) =>
        node.Ancestors().Any(static ancestor => ancestor is ConstructorDeclarationSyntax { Modifiers: var modifiers } && !modifiers.Any(SyntaxKind.StaticKeyword)
            || ancestor is EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax or VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax } });

    private static CarriedCodec Emit(CarriedCode code, INamedTypeSymbol named, List<(INamedTypeSymbol Type, CarriedCodec Codec, string Name)> codecs)
    {
        var codec = new CarriedCodec(code.Next(), CarriedCode.Name(named)) { Rebuild = true, Fill = codecs.Exists(static each => each.Codec.Fill) };
        var arms = codecs.Select(static (each, index) => CarriedCode.Name(each.Type) + " x" + index + " => " + Values + ".Join(new string[] { " + SymbolDisplay.FormatLiteral(each.Name, true) + ", C" + each.Codec.Id + "(x" + index + ") })");
        code.Add("internal static string C" + codec.Id + "(" + codec.Type + " v) => v switch { null => null, " + string.Join(", ", arms) + ", _ => " + Values + ".Join(new string[] { \"\", null }) };");
        var cases = codecs.Select(static each => "case " + SymbolDisplay.FormatLiteral(each.Name, true) + ": { " + Read(each.Type, each.Codec) + " }");
        code.Add("internal static bool W" + codec.Id + "(" + codec.Type + " c, string s, out " + codec.Type + " v) { v = null; if (s == null) return true; if (!" + Values + ".TrySplit(s, out var p) || p.Length != 2) return false; switch (p[0]) { case \"\": v = c; return true; " + string.Join(" ", cases) + " } return false; }");
        code.Add("internal static bool P" + codec.Id + "(string s, out " + codec.Type + " v) => W" + codec.Id + "(null, s, out v);");
        code.Add("internal static bool F" + codec.Id + "(" + codec.Type + " o, string s) => s == null || (W" + codec.Id + "(o, s, out var v) && ReferenceEquals(v, o));");
        return codec;
    }

    /// <summary>The statements that read a concrete type's text <c>p[1]</c> into <c>v</c>, from <c>c</c> when it is of exactly that type.</summary>
    private static string Read(INamedTypeSymbol type, CarriedCodec codec)
    {
        var name = CarriedCode.Name(type);
        if (codec.Fill)
        {
            return "if (c != null && c.GetType() == typeof(" + name + ")) { v = c; return F" + codec.Id + "((" + name + ")c, p[1]); } if (!P" + codec.Id + "(p[1], out var y)) return false; v = y; return y != null;";
        }

        return codec.Rebuild
            ? "if (!W" + codec.Id + "(c as " + name + ", p[1], out var y)) return false; v = y; return true;"
            : "if (!P" + codec.Id + "(p[1], out var y)) return false; v = y; return true;";
    }

    private static string Kind(ITypeSymbol type) => type.TypeKind == TypeKind.Delegate ? "it is a delegate" : "it is a command";

    private static int Depth(INamedTypeSymbol type)
    {
        var depth = 0;
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            depth++;
        }

        return depth;
    }

    /// <summary>The concrete types the build sees derive from a type or implement it: in the app's assembly and in the one that declares it, when the build reads it.</summary>
    private static IEnumerable<INamedTypeSymbol> Concrete(Compilation compilation, IAssemblySymbol? declaring, INamedTypeSymbol named)
    {
        var assemblies = new List<IAssemblySymbol> { compilation.Assembly };
        if (declaring is not null && !SymbolEqualityComparer.Default.Equals(declaring, compilation.Assembly))
        {
            assemblies.Add(declaring);
        }

        var target = named.OriginalDefinition;
        return assemblies.SelectMany(static assembly => Types(assembly.GlobalNamespace))
            .Where(type => !type.IsAbstract && type.TypeKind is TypeKind.Class or TypeKind.Struct && Derives(type, target))
            .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default);
    }

    private static bool Derives(INamedTypeSymbol type, INamedTypeSymbol target) =>
        target.TypeKind == TypeKind.Interface
            ? type.AllInterfaces.Any(face => SymbolEqualityComparer.Default.Equals(face.OriginalDefinition, target))
            : Bases(type).Any(base_ => SymbolEqualityComparer.Default.Equals(base_.OriginalDefinition, target));

    private static IEnumerable<INamedTypeSymbol> Bases(INamedTypeSymbol type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol space)
    {
        foreach (var member in space.GetMembers())
        {
            if (member is INamespaceSymbol inner)
            {
                foreach (var type in Types(inner))
                {
                    yield return type;
                }
            }
            else if (member is INamedTypeSymbol type)
            {
                yield return type;
                foreach (var nested in Nested(type))
                {
                    yield return nested;
                }
            }
        }
    }

    private static IEnumerable<INamedTypeSymbol> Nested(INamedTypeSymbol type)
    {
        foreach (var inner in type.GetTypeMembers())
        {
            yield return inner;
            foreach (var deeper in Nested(inner))
            {
                yield return deeper;
            }
        }
    }
}
