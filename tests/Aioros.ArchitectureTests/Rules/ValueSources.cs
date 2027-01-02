using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.ArchitectureTests.Rules;

/// <summary>
/// The reads of where a property's value comes from, rather than what it is: Avalonia's <c>IsSet</c>, <c>GetDiagnostic</c>,
/// <c>GetBaseValue</c> and <c>IsAnimating</c>, and any <c>BindingPriority</c> the code compares or returns (a priority given
/// to <c>SetValue</c> or <c>Bind</c> writes a value, and reads none). Writers decide by a property's effective value, as
/// Avalonia's renderer and layout do; only the sites below need its source, each for the reason it gives
/// (docs/architecture.md, "Writers read effective values").
/// </summary>
public static class ValueSources
{
    private static readonly ImmutableHashSet<string> Reads = ["IsSet", "GetDiagnostic", "GetBaseValue", "IsAnimating"];

    private static readonly ImmutableHashSet<string> Writes = ["SetValue", "Bind"];

    /// <summary>Every member allowed to read a value's source, by project, type and member, with its reason.</summary>
    public static ImmutableDictionary<string, string> Documented { get; } = new Dictionary<string, string>
    {
        ["Aioros.Avalonia: AttachedWriters.Own"] = "Theme: a context menu the control's theme gives every such control, which the browser's own menu replaces, told from one the app gives",
        ["Aioros.Avalonia: BehaviorTriggers.Baselines"] = "Kept state: what the app or a handler set itself, recorded or put back as it was (a property's local value before a behavior's triggers ran)",
        ["Aioros.Avalonia: BindingFormats.Priority"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (a binding's priority: the element's own or a style's)",
        ["Aioros.Avalonia: BoundSelections.Held"] = "Kept state: what the app or a handler set itself, recorded or put back as it was (a selection mode to restore after a bound list fills)",
        ["Aioros.Avalonia: BoundSelections.Inherits"] = "Scope: where an element sets its own DataContext, which starts a new binding scope for the plan",
        ["Aioros.Avalonia: LiftedChildren.Moves"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (a transform the app gives a control, which it may move later, unlike a theme's identity placeholder)",
        ["Aioros.Avalonia: LiftedChildren.Set"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (an item template's transform or effect that a state trigger or an animation does not give, so every model's page lifts the same children)",
        ["Aioros.Avalonia: ConstantBindings.OwnValue"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (a property no source sets holds its default whatever the model)",
        ["Aioros.Avalonia: ControlEffects.Content"] = "Kept state: what the app or a handler set itself, recorded or put back as it was (a content a handler set, which travels sealed)",
        ["Aioros.Avalonia: ControlEffects.RecordScopes"] = "Kept state: what the app or a handler set itself, recorded or put back as it was (a theme variant a handler set, which travels sealed)",
        ["Aioros.Avalonia: ControlEffects.StateOf"] = "Kept state: what the app or a handler set itself, recorded or put back as it was (the local values and bound classes a handler set, which travel sealed)",
        ["Aioros.Avalonia: CultureDefaults.Apply"] = "Choice: the request's culture fills a value only where the app chose none",
        ["Aioros.Avalonia: DataGridWriters.Realized"] = "Kept state: what the app or a handler set itself, recorded or put back as it was (a grid's own height and maximum, put back after its rows are realized)",
        ["Aioros.Avalonia: Detached.ctor"] = "Kept state: what the app or a handler set itself, recorded or put back as it was (a calendar's own DataContext, put back after it is drawn detached)",
        ["Aioros.Avalonia: Drag.IsItem"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (a drag item set or bound, marked the same for every model)",
        ["Aioros.Avalonia: Drag.IsTarget"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (a drop target set or bound, marked the same for every model)",
        ["Aioros.Avalonia: FocusRings.Hidden"] = "Avalonia's rule: a FocusAdorner set to none hides the ring, an unset one is the adorner layer's default (Control.cs:406-408)",
        ["Aioros.Avalonia: FreshValues.Read"] = "Scope: where an element sets its own DataContext, which starts a new binding scope for the plan",
        ["Aioros.Avalonia: GuaranteedInputs.AttachedByLibrary"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (an attached property of another library set or bound on the input, whose behavior the plan cannot guarantee)",
        ["Aioros.Avalonia: Hierarchies.StyleFlags"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (a container's flag a style binds to its item)",
        ["Aioros.Avalonia: InheritedValues.FromAncestor"] = "Inheritance: an inherited value that comes from an ancestor, which CSS inherits as Avalonia does",
        ["Aioros.Avalonia: InheritedValues.Own"] = "Inheritance: an inherited property's own value, from any source, written where CSS would inherit the parent's",
        ["Aioros.Avalonia: LocalBindings.Followable"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (a binding of the element's own or a style's simple path)",
        ["Aioros.Avalonia: LocalValues.Read"] = "Kept state: what the app or a handler set itself, recorded or put back as it was (the local and animated values held while a look is snapshot)",
        ["Aioros.Avalonia: NumberFields.Set"] = "Choice: a spin from no value starts at the minimum or maximum only where the app set one, as NumericUpDown.OnIncrement and OnDecrement read it",
        ["Aioros.Avalonia: NumberTexts.Bind"] = "Choice: the request's culture fills a value only where the app chose none",
        ["Aioros.Avalonia: NumberTexts.Plannable"] = "Choice: the request's culture parses the typed text only where the app chose no number format, as NumberTexts.Bind fills it",
        ["Aioros.Avalonia: PageComposer.ReleaseBindings"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (a binding that writes to its source, released with the page)",
        ["Aioros.Avalonia: ScrollOffsets.Set"] = "Kept state: what the app or a handler set itself, recorded or put back as it was (an offset the app's code set before the first layout)",
        ["Aioros.Avalonia: SettledValues.Of"] = "Settled: the value under the animations running on a property, which the web writes at rest under its keyframes",
        ["Aioros.Avalonia: ShapeWriters.Styled"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (a shape's size a style gives, which a state or a container query may change)",
        ["Aioros.Avalonia: StyleBindings.Of"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (a binding a style's setter gives)",
        ["Aioros.Avalonia: StyleContext.Own"] = "Look key: the values that outrank every style, which make two controls' looks differ",
        ["Aioros.Avalonia: StyleContext.Values"] = "Look key: the values that outrank every style, which make two controls' looks differ",
        ["Aioros.Markup: FilePicker.AllowsMultiple"] = "Plan: whether the value varies per request, so the plan makes it a slot or a branch (a Files property set or bound chooses several files whatever its value)",
    }.ToImmutableDictionary(StringComparer.Ordinal);

    /// <summary>The value-source API the node reads, or null.</summary>
    public static string? Api(SyntaxNode node) => node switch
    {
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: var name } } when Reads.Contains(name) => name,
        InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.Text: var name } } when Reads.Contains(name) => name,
        MemberAccessExpressionSyntax access when Rightmost(access.Expression) == "BindingPriority" && !Written(access) => "BindingPriority",
        _ => null,
    };

    /// <summary>The type and member a node is in: <c>Type.Member</c>, local functions and lambdas counting as their member.</summary>
    public static string Site(SyntaxNode node)
    {
        var member = node.Ancestors().OfType<MemberDeclarationSyntax>().First(static declaration => declaration is not BaseTypeDeclarationSyntax);
        var type = member.Ancestors().OfType<BaseTypeDeclarationSyntax>().First().Identifier.Text;
        return $"{type}.{member switch
        {
            MethodDeclarationSyntax method => method.Identifier.Text,
            PropertyDeclarationSyntax property => property.Identifier.Text,
            ConstructorDeclarationSyntax => "ctor",
            FieldDeclarationSyntax field => field.Declaration.Variables[0].Identifier.Text,
            _ => member.Kind().ToString(),
        }}";
    }

    private static string? Rightmost(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.Text,
        MemberAccessExpressionSyntax access => access.Name.Identifier.Text,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.Text,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
        _ => null,
    };

    private static bool Written(MemberAccessExpressionSyntax access) =>
        access.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } }
        && invocation.Expression is MemberAccessExpressionSyntax { Name.Identifier.Text: var name } && Writes.Contains(name);
}
