using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Aioros.Generators.Pages;

/// <summary>The calls that hand off to code registered elsewhere (<see cref="Handoffs"/>), followed where the body creates the delegate they run.</summary>
internal sealed partial class AnywhereCommands
{
    private readonly Dictionary<ISymbol, bool> _holding = new(SymbolEqualityComparer.Default);

    private bool HandsOff(IOperation operation) =>
        Handoffs.Refused(operation) || (Handoffs.Runs(operation, out var value) && !Created(value));

    /// <summary>
    /// Whether a delegate is one the body creates, whose code is judged as the command's own: a lambda, a local function
    /// or a method group, a local the body gives only such delegates, a parameter every call in sight gives only such
    /// delegates (<see cref="Handoffs.Parameter"/>), or the model's own change event, whose handlers the model's chain
    /// subscribes (<see cref="Quiet"/>).
    /// </summary>
    private bool Created(IOperation? value) => Handoffs.Unwrapped(value) switch
    {
        null => false,
        IOperation operation when Handoffs.Handler(operation) is not null || Handoffs.Empty(operation) => true,
        IEventReferenceOperation reference => InApp(reference.Event) && Subscriptions.Contains(reference.Event.Name, StringComparer.Ordinal),
        IOperation operation when Handoffs.Local(operation, out var values) is { } local => Holds(local, values),
        IOperation operation when Handoffs.Parameter(operation, app, out var arguments, cancellationToken) is { } parameter => Holds(parameter, arguments),
        _ => false,
    };

    /// <summary>Whether every value a local or a parameter is given is a delegate created where it is given, each lambda's and method group's code judged as the command's own; one being followed already is judged where it is first reached.</summary>
    private bool Holds(ISymbol local, IEnumerable<IOperation> values)
    {
        if (_holding.ContainsKey(local))
        {
            return true;
        }

        _holding.Add(local, true);
        try
        {
            return values.Any() && values.All(value => Created(value) && (Handoffs.Handler(value) is not { } handler || !Touches(handler)));
        }
        finally
        {
            _holding.Remove(local);
        }
    }
}
