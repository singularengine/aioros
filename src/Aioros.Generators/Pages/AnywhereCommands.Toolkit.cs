using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Aioros.Generators.Pages;

/// <summary>
/// The members CommunityToolkit.Mvvm's generator writes, which the generator cannot see (generators do not see each
/// other's output), modeled from the declarations they come from: a <c>[RelayCommand]</c> method's command and an
/// <c>[ObservableProperty]</c> field's property, with what their setters and change notifications run.
/// </summary>
internal sealed partial class AnywhereCommands
{
    private readonly System.Collections.Generic.Dictionary<ISymbol, bool> _notifies = new(SymbolEqualityComparer.Default);

    private readonly System.Collections.Generic.Dictionary<ISymbol, bool> _quiet = new(SymbolEqualityComparer.Default);

    private const string Toolkit = "CommunityToolkit.Mvvm.";

    private const string ObservableProperty = "CommunityToolkit.Mvvm.ComponentModel.ObservablePropertyAttribute";

    private const string Recipients = "CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedRecipientsAttribute";

    private static readonly string[] Notifications = ["OnPropertyChanged", "OnPropertyChanging"];

    private static readonly string[] Subscriptions = ["PropertyChanged", "PropertyChanging", "CollectionChanged", "ErrorsChanged"];

    private static readonly string[] Emitted = ["Routes", "AiorosSources"];

    private static readonly string[] CommandMembers = ["Execute", "ExecuteAsync", "CanExecute", "NotifyCanExecuteChanged", "Cancel"];

    /// <summary>
    /// Whether a member CommunityToolkit generates on a type touches nothing of Avalonia, or nothing when the name is not
    /// one it generates: <c>SaveCommand</c> runs its <c>[RelayCommand]</c> method <c>Save</c> or <c>SaveAsync</c> and its
    /// <c>CanExecute</c> member; <c>Title</c>, the property of an <c>[ObservableProperty]</c> field <c>_title</c>, runs
    /// what its setter runs where it is assigned, and only reads <c>_title</c> where it is read.
    /// </summary>
    private bool? Modeled(ITypeSymbol type, string name, bool assigned = true)
    {
        if (Generated(type, name) is { } method)
        {
            return Calls(method) && Enabled(type, method);
        }

        return Members(type).OfType<IFieldSymbol>().FirstOrDefault(field => Generates(field) == name && Has(field, ObservableProperty)) is { } observed
            ? !assigned || (Hooks(observed.ContainingType, name) && !Broadcasts(observed) && Validated(observed) && Notifies(type))
            : null;
    }

    /// <summary>The method a toolkit's generator turns into this command property: CommunityToolkit's <c>[RelayCommand]</c> and ReactiveUI's <c>[ReactiveCommand]</c>, <c>Save</c> or <c>SaveAsync</c> for <c>SaveCommand</c>.</summary>
    private static IMethodSymbol? Generated(ITypeSymbol type, string name) =>
        name.EndsWith("Command", StringComparison.Ordinal) && name.Substring(0, name.Length - "Command".Length) is var method
            ? Members(type).OfType<IMethodSymbol>().FirstOrDefault(candidate => (candidate.Name == method || candidate.Name == method + "Async")
                && candidate.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() is "CommunityToolkit.Mvvm.Input.RelayCommandAttribute" or "ReactiveUI.SourceGenerators.ReactiveCommandAttribute"))
            : null;

    /// <summary>Whether a <c>[RelayCommand]</c>'s <c>CanExecute</c> member, a method or a property of the type, touches nothing of Avalonia.</summary>
    private bool Enabled(ITypeSymbol type, IMethodSymbol method) =>
        method.GetAttributes().SelectMany(attribute => attribute.NamedArguments).Where(argument => argument.Key == "CanExecute").Select(argument => argument.Value.Value as string).FirstOrDefault() is not { } name
        || Members(type).FirstOrDefault(member => member.Name == name) switch
        {
            IMethodSymbol check => Calls(check),
            IPropertySymbol property => Reads(property),
            null => Modeled(type, name, assigned: false) == true,
            _ => true,
        };

    private static string Generates(IFieldSymbol field)
    {
        var name = field.Name.StartsWith("m_", StringComparison.Ordinal) ? field.Name.Substring(2) : field.Name.TrimStart('_');
        return name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name.Substring(1);
    }

    /// <summary>Whether the setter another generator writes for a partial property runs nothing of Avalonia: its change methods (<see cref="Hooks"/>), its validation (<see cref="Validated"/>) and the type's change notification (<see cref="Notifies"/>).</summary>
    private bool Changes(IMethodSymbol accessor) =>
        accessor.MethodKind != MethodKind.PropertySet || accessor.AssociatedSymbol is not IPropertySymbol { IsPartialDefinition: true } property
        || (Hooks(property.ContainingType, property.Name) && !Broadcasts(property) && Validated(property) && Notifies(property.ContainingType));

    /// <summary>
    /// Whether the change methods the setter CommunityToolkit generates calls, <c>On&lt;Name&gt;Changing</c> and
    /// <c>On&lt;Name&gt;Changed</c>, touch nothing of Avalonia where the code implements them.
    /// </summary>
    private bool Hooks(INamedTypeSymbol type, string name) =>
        Members(type).OfType<IMethodSymbol>()
            .Where(method => method.Name == "On" + name + "Changing" || method.Name == "On" + name + "Changed")
            .Select(method => method.PartialImplementationPart ?? method)
            .Where(method => method.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax(cancellationToken) is MethodDeclarationSyntax { Body: not null } or MethodDeclarationSyntax { ExpressionBody: not null }))
            .All(Calls);

    /// <summary>Whether a property's change is broadcast beyond the model (<c>[NotifyPropertyChangedRecipients]</c>), to recipients whose code the generator does not read.</summary>
    private static bool Broadcasts(ISymbol member) => Has(member, Recipients);

    /// <summary>
    /// Whether raising a change on a model touches nothing of Avalonia: no type of its chain broadcasts its changes, and
    /// the overrides of <c>OnPropertyChanged</c> and <c>OnPropertyChanging</c> in the code, in its chain or in a type
    /// derived from it, touch nothing of Avalonia.
    /// </summary>
    private bool Notifies(ITypeSymbol type) =>
        Once(_notifies, type, () => !Chain(type).Any(current => Broadcasts(current))
            && Members(type).OfType<IMethodSymbol>().Where(method => Notifications.Contains(method.Name, StringComparer.Ordinal) && method.IsVirtual && !method.IsOverride)
                .All(method => Running(method, type).All(Calls)));

    /// <summary>The overrides of a virtual member in the code that run on a model of this type: in its chain, or in a type derived from it.</summary>
    private System.Collections.Generic.IEnumerable<IMethodSymbol> Running(IMethodSymbol method, ITypeSymbol type) =>
        Implementations(method).Where(implementation => Related(implementation.ContainingType, type));

    private bool Related(INamedTypeSymbol candidate, ITypeSymbol type) =>
        Chain(candidate).Any(current => Id(current) == Id(type)) || Chain(type).Any(current => Id(current) == Id(candidate));

    /// <summary>Whether a method of CommunityToolkit raises a change on the model it is called on.</summary>
    private static bool Raises(IMethodSymbol method) =>
        method.ContainingNamespace?.ToDisplayString().StartsWith(Toolkit, StringComparison.Ordinal) == true
        && (method.Name.StartsWith("OnPropertyChang", StringComparison.Ordinal) || method.Name.StartsWith("SetProperty", StringComparison.Ordinal));

    /// <summary>
    /// Whether the handlers the code of a model's chain subscribes to a change event (<c>PropertyChanged</c>,
    /// <c>CollectionChanged</c>), which run on any change, touch nothing of Avalonia: each is a lambda, a method group or
    /// a local function whose body is judged as the command's own code; a handler that is none of them is not followed.
    /// </summary>
    private bool Quiet(INamedTypeSymbol type) =>
        Once(_quiet, type.OriginalDefinition, () => Chain(type).Where(InApp).SelectMany(current => current.DeclaringSyntaxReferences)
            .SelectMany(reference => reference.GetSyntax(cancellationToken).DescendantNodes().OfType<AssignmentExpressionSyntax>())
            .Where(assignment => assignment.IsKind(SyntaxKind.AddAssignmentExpression) && Subscriptions.Contains(Name(assignment.Left), StringComparer.Ordinal))
            .All(Handles));

    private bool Handles(AssignmentExpressionSyntax subscription) =>
        Readable(subscription.SyntaxTree)
        && Model(subscription.SyntaxTree).GetOperation(subscription, cancellationToken) is IEventAssignmentOperation { Adds: true } assignment
        && Handler(assignment.HandlerValue) is { } handler
        && !Touches(handler);

    private static IOperation? Handler(IOperation operation) => operation switch
    {
        IDelegateCreationOperation creation => Handler(creation.Target),
        IConversionOperation conversion => Handler(conversion.Operand),
        IAnonymousFunctionOperation or IMethodReferenceOperation => operation,
        _ => null,
    };

    private static string Name(ExpressionSyntax expression) => expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        _ => string.Empty,
    };

    private System.Collections.Generic.IEnumerable<INamedTypeSymbol> Chain(ITypeSymbol type)
    {
        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            yield return Code(current) as INamedTypeSymbol ?? current;
        }
    }

    /// <summary>
    /// Whether code that does not bind in the generator's compilation is a member CommunityToolkit generates and touches
    /// nothing of Avalonia: a generated name, bare, after <c>this.</c> or after a receiver of a known type, a command
    /// member called on a generated command, or an expression whose only unbound parts are such names. Anything else
    /// (a member another generator writes, an inaccessible or ambiguous member) is not followed, so it touches.
    /// </summary>
    private bool Unbound(IInvalidOperation invalid) =>
        invalid.Syntax switch
        {
            SimpleNameSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax or ObjectCreationExpressionSyntax => Written(invalid.Syntax),
            AssignmentExpressionSyntax or PostfixUnaryExpressionSyntax or PrefixUnaryExpressionSyntax or AwaitExpressionSyntax or ParenthesizedExpressionSyntax or BinaryExpressionSyntax or ArgumentSyntax
                => invalid.ChildOperations.Any(child => child is IInvalidOperation || child.Descendants().Any(descendant => descendant is IInvalidOperation)),
            _ => false,
        };

    private bool Written(SyntaxNode syntax)
    {
        switch (syntax)
        {
            case ExpressionSyntax expression when Emitting(expression) || Qualifies(expression):
                return true;
            case SimpleNameSyntax name:
                return Enclosing(name) is { } type && Modeled(type, name.Identifier.ValueText, GeneratedReads.Assigned(name)) == true;
            case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access:
                return Enclosing(access) is { } owner && Modeled(owner, access.Name.Identifier.ValueText, GeneratedReads.Assigned(access)) == true;
            case MemberAccessExpressionSyntax access when Emitting(access.Expression):
                return true;
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } when Emitting(access.Expression):
                return true;
            case MemberAccessExpressionSyntax access when CommandMembers.Contains(access.Name.Identifier.ValueText, StringComparer.Ordinal) && Command(access.Expression):
                return Written(access.Expression);
            case MemberAccessExpressionSyntax access:
                return Model(access.SyntaxTree).GetTypeInfo(access.Expression, cancellationToken).Type is { TypeKind: not TypeKind.Error } receiver
                    ? Modeled(Code(receiver), access.Name.Identifier.ValueText, GeneratedReads.Assigned(access)) == true
                    : Reads(access);
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } when CommandMembers.Contains(access.Name.Identifier.ValueText, StringComparer.Ordinal) && Command(access.Expression):
                return Written(access.Expression);
            case InvocationExpressionSyntax invocation:
                return Reads(invocation);
            case ObjectCreationExpressionSyntax creation:
                return Reads(creation);
            default:
                return false;
        }
    }

    /// <summary>
    /// Whether an expression that does not bind because it reads a property CommunityToolkit generates from an
    /// <c>[ObservableProperty]</c> field of the model (<c>Name.Trim()</c>, <c>this.Name.Length</c>) runs nothing of
    /// Avalonia: the generated getter returns the field, so the expression is bound again with the field in the
    /// property's place, and the member it reaches is judged as bound code is. One that still does not bind is not followed.
    /// </summary>
    private bool Reads(ExpressionSyntax expression) =>
        Enclosing(expression) is { } owner
        && GeneratedReads.Bind(Model(expression.SyntaxTree), expression, name => Field(owner, name), cancellationToken) switch
        {
            IMethodSymbol { MethodKind: MethodKind.DelegateInvoke } => false,
            IMethodSymbol { MethodKind: MethodKind.Constructor } constructor => Free(constructor.ContainingType) && Calls(constructor),
            IMethodSymbol method => Calls(method.ReducedFrom ?? method) && Free(method.ReturnType),
            IPropertySymbol property => Through(property.GetMethod, property),
            IFieldSymbol field => InApp(field) || Free(field.ContainingType),
            _ => false,
        };

    private static string? Field(ITypeSymbol owner, string name) =>
        Members(owner).OfType<IFieldSymbol>().FirstOrDefault(field => Generates(field) == name && Has(field, ObservableProperty))?.Name;

    /// <summary>Whether an unbound name is a class Aioros's own generators write into <c>Aioros.Generated</c> for the app, whose members only build strings: <c>Routes</c> and <c>AiorosSources</c>.</summary>
    private bool Emitting(ExpressionSyntax expression) =>
        (expression is IdentifierNameSyntax || (expression is MemberAccessExpressionSyntax { Expression: var space } && space.ToString() is "Aioros.Generated" or "global::Aioros.Generated"))
        && Emitted.Contains(Name(expression), StringComparer.Ordinal) && Model(expression.SyntaxTree).GetSymbolInfo(expression, cancellationToken).Symbol is null;

    /// <summary>Whether an unbound name only qualifies one of those classes (<c>Aioros.Generated</c> in <c>Aioros.Generated.Routes</c>).</summary>
    private bool Qualifies(ExpressionSyntax expression) =>
        expression.Parent is MemberAccessExpressionSyntax parent && parent.Expression == expression && (Emitting(parent) || Qualifies(parent));

    private static bool Command(ExpressionSyntax expression) => Name(expression).EndsWith("Command", StringComparison.Ordinal);

    private ITypeSymbol? Enclosing(SyntaxNode node) =>
        Model(node.SyntaxTree).GetEnclosingSymbol(node.SpanStart, cancellationToken) is { } symbol ? symbol as INamedTypeSymbol ?? symbol.ContainingType : null;

    private static bool Has(ISymbol symbol, string attribute) => symbol.GetAttributes().Any(candidate => candidate.AttributeClass?.ToDisplayString() == attribute);
}
