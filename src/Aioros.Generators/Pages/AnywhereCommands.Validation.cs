using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Aioros.Generators.Pages;

/// <summary>
/// The validation a change runs: CommunityToolkit's setter for a <c>[NotifyDataErrorInfo]</c> property, and
/// <c>ObservableValidator</c>'s validating members, run every <c>ValidationAttribute</c> of the property, as
/// <c>Validator.TryValidateProperty</c> does, so each attribute is judged as the command's own code.
/// </summary>
internal sealed partial class AnywhereCommands
{
    private const string NotifyDataErrorInfo = "CommunityToolkit.Mvvm.ComponentModel.NotifyDataErrorInfoAttribute";

    private const string ValidationAttribute = "System.ComponentModel.DataAnnotations.ValidationAttribute";

    private const string CustomValidation = "System.ComponentModel.DataAnnotations.CustomValidationAttribute";

    private const string Validator = "CommunityToolkit.Mvvm.ComponentModel.ObservableValidator";

    private static readonly string[] Validating = ["ValidateAllProperties", "ValidateProperty", "TrySetProperty"];

    private readonly Dictionary<ISymbol, bool> _valid = new(SymbolEqualityComparer.Default);

    /// <summary>Whether a change of a property or of the field it is generated from, validated where it or its type is marked <c>[NotifyDataErrorInfo]</c>, runs nothing of Avalonia.</summary>
    private bool Validated(ISymbol member) =>
        !(Has(member, NotifyDataErrorInfo) || Chain(member.ContainingType).Any(type => Has(type, NotifyDataErrorInfo))) || Valid(member);

    /// <summary>Whether every <c>ValidationAttribute</c> of a member runs nothing of Avalonia.</summary>
    private bool Valid(ISymbol member) => member.GetAttributes().All(Checks);

    private bool Checks(AttributeData attribute)
    {
        if (attribute.AttributeClass is not { } type || !Chain(type).Any(current => current.ToDisplayString() == ValidationAttribute))
        {
            return true;
        }

        if (type.ToDisplayString() == CustomValidation)
        {
            return attribute.ConstructorArguments.Length == 2 && attribute.ConstructorArguments[0].Value is INamedTypeSymbol owner && attribute.ConstructorArguments[1].Value is string name
                && Members(Code(owner)).OfType<IMethodSymbol>().Where(method => method.Name == name && method.IsStatic).ToList() is { Count: > 0 } methods
                && methods.All(Calls);
        }

        return Free(type)
            && (attribute.AttributeConstructor is not { } constructor || Calls(constructor))
            && attribute.NamedArguments.All(argument => Members(type).OfType<IPropertySymbol>().FirstOrDefault(property => property.Name == argument.Key) is not { } property || Through(property.SetMethod, property))
            && Chain(type).TakeWhile(current => current.ToDisplayString() != ValidationAttribute)
                .SelectMany(current => current.GetMembers().OfType<IMethodSymbol>().Where(method => method.IsOverride))
                .All(Calls);
    }

    /// <summary>Whether a call validates the model it is called on (<c>ValidateAllProperties</c>, a validating <c>SetProperty</c>), and the attributes of every member of the model then run nothing of Avalonia.</summary>
    private bool Validates(IInvocationOperation invocation, ITypeSymbol receiver) =>
        invocation.TargetMethod.ContainingType?.OriginalDefinition.ToDisplayString() != Validator
        || !(Validating.Contains(invocation.TargetMethod.Name, StringComparer.Ordinal) || (invocation.TargetMethod.Name == "SetProperty" && invocation.TargetMethod.Parameters.Any(parameter => parameter.Name == "validate")))
        || Once(_valid, receiver.OriginalDefinition, () => Members(receiver).Where(member => member is IPropertySymbol or IFieldSymbol).All(Valid));
}
