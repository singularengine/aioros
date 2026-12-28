using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// Walks the given fields that may hold objects the model's own members also hold: a service the container hands a
/// model's constructor, or an object a static member holds, whose type reaches one of the graph's (Fold's trial, whose
/// runs the model's current run is one of). The graph then names those objects by their places under the given field,
/// so a member that points into it points at the same object on the next post, and nothing reachable from it is carried
/// or written. A given field that reaches none of the graph's types is still kept unwalked, as it costs a walk per post.
/// </summary>
internal static class GivenWalks
{
    /// <summary>Marks the given fields to walk and gives them the shape of their type.</summary>
    /// <param name="graph">The graph.</param>
    /// <param name="container">Whether the container hands the pages' models a value of the type.</param>
    public static void Walk(ViewModelGraph graph, Func<ITypeSymbol, bool> container)
    {
        for (var index = 0; index < graph.Types.Count; index++)
        {
            foreach (var field in graph.Types[index].Fields ?? [])
            {
                if (field is { Given: true, Walked: false, Type: INamedTypeSymbol { IsValueType: false } named } && (field.Static || container(named)) && graph.Own(named) && Reaches(graph, named, new HashSet<string>(StringComparer.Ordinal)))
                {
                    field.Walked = true;
                    field.Shape = graph.Of(named);
                }
            }
        }
    }

    private static bool Reaches(ViewModelGraph graph, ITypeSymbol type, HashSet<string> seen)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                return Reaches(graph, array.ElementType, seen);
            case INamedTypeSymbol named:
                if (named.TypeArguments.Any(argument => Reaches(graph, argument, seen)))
                {
                    return true;
                }

                var name = GraphTypes.Name(named);
                if (!graph.Own(named) || named.IsGenericType || !seen.Add(name))
                {
                    return false;
                }

                return graph.Holds(name) || graph.Concrete(named).Any(concrete => Fields(graph, concrete).Any(field => Reaches(graph, field, seen)));
            default:
                return false;
        }
    }

    private static IEnumerable<ITypeSymbol> Fields(ViewModelGraph graph, INamedTypeSymbol type)
    {
        for (var current = type; current is not null && graph.Own(current); current = current.BaseType)
        {
            foreach (var field in graph.Source(current).GetMembers().OfType<IFieldSymbol>().Where(static field => !field.IsStatic && !field.IsConst))
            {
                yield return field.Type;
            }
        }
    }
}
