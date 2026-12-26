using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// A scroll viewer the page's code keeps at another's offset: a handler of a named viewer's <c>ScrollChanged</c> that only
/// sets another named viewer's <c>Offset</c> from the first one's (<c>Gutter.Offset = new Vector(0, Strand.Offset.Y)</c>,
/// <c>Gutter.Offset = Strand.Offset</c>, <c>Gutter.Offset.WithY(Strand.Offset.Y)</c>), as a line-number gutter follows its
/// text. The browser keeps the follower at the leader's scroll on those axes itself, so the follower is a
/// <c>HandlerSite</c> of kind <see cref="Vertical"/>, <see cref="Horizontal"/> or <see cref="Both"/> naming its leader, and
/// neither the handler (<c>AIOROS066</c>) nor the assignment (<c>AIOROS069</c>) is reported.
/// </summary>
internal static class ScrollFollows
{
    public const char Vertical = 'V';

    public const char Horizontal = 'H';

    public const char Both = 'S';

    private const string Event = "ScrollChanged";

    /// <summary>The follower's site and where its handler is subscribed, when the assignment is one of a handler that only keeps viewers at its viewer's offset.</summary>
    public static (HandlerTarget Site, Location Subscription)? Of(ClassDeclarationSyntax type, HandlerTargets targets, AssignmentExpressionSyntax assignment)
    {
        if (Handler(type, targets, assignment) is not { } handler || Axes(targets, assignment, handler.Leader) is not { } kind
            || !handler.Body.All(statement => statement is AssignmentExpressionSyntax other && Axes(targets, other, handler.Leader) is not null))
        {
            return null;
        }

        var follower = targets.Of(((MemberAccessExpressionSyntax)assignment.Left).Expression)!;
        return (new HandlerTarget(follower.Owner, follower.File, follower.Line, follower.Column, follower.Of, follower.Class, kind) { Leader = handler.Target }, handler.At);
    }

    /// <summary>The axes an assignment keeps a named viewer at the leader's offset on, as a site's kind, or nothing when it does anything else.</summary>
    private static char? Axes(HandlerTargets targets, AssignmentExpressionSyntax assignment, string leader)
    {
        if (!assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) || assignment.Left is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Offset" } left
            || targets.Of(left.Expression) is not { File: not null } || Name(left.Expression) is not { } follower || follower == leader)
        {
            return null;
        }

        var (x, y) = assignment.Right switch
        {
            MemberAccessExpressionSyntax whole when Offset(whole, leader) => (true, true),
            BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: { Count: 2 } parts } created when created is ImplicitObjectCreationExpressionSyntax || (created as ObjectCreationExpressionSyntax)?.Type.ToString() is "Vector" or "Avalonia.Vector" or "global::Avalonia.Vector"
                => (Part(parts[0].Expression, leader, follower, "X"), Part(parts[1].Expression, leader, follower, "Y")),
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "WithX" or "WithY" } with, ArgumentList.Arguments: { Count: 1 } only }
                when with.Expression is MemberAccessExpressionSyntax own && Offset(own, follower)
                => With(with.Name.Identifier.ValueText == "WithX", only[0].Expression, leader, follower),
            _ => (null, null),
        };
        return (x, y) switch
        {
            (true, true) => Both,
            (true, false) => Horizontal,
            (false, true) => Vertical,
            _ => null,
        };
    }

    private static (bool? X, bool? Y) With(bool across, ExpressionSyntax value, string leader, string follower) =>
        across ? (Part(value, leader, follower, "X"), false) : (false, Part(value, leader, follower, "Y"));

    /// <summary>Whether a coordinate is the leader's on its axis (true), stays (zero or the follower's own, false), or is anything else (null).</summary>
    private static bool? Part(ExpressionSyntax part, string leader, string follower, string axis)
    {
        if (part is MemberAccessExpressionSyntax coordinate && coordinate.Name.Identifier.ValueText == axis && coordinate.Expression is MemberAccessExpressionSyntax offset)
        {
            return Offset(offset, leader) ? true : Offset(offset, follower) ? false : null;
        }

        return part.IsKind(SyntaxKind.NumericLiteralExpression) && ((LiteralExpressionSyntax)part).Token.Value is var value && Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture) == 0 ? false : null;
    }

    private static bool Offset(MemberAccessExpressionSyntax member, string viewer) => member.Name.Identifier.ValueText == "Offset" && Name(member.Expression) == viewer;

    private static string? Name(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member => member.Name.Identifier.ValueText,
        _ => null,
    };

    /// <summary>
    /// The handler of a named viewer's <c>ScrollChanged</c> the assignment is in: a lambda subscribed with <c>+=</c>, or a
    /// method its XAML (<c>ScrollChanged="OnScrolled"</c>) or its code subscribes; its statements, the viewer and the subscription.
    /// </summary>
    private static Handled? Handler(ClassDeclarationSyntax type, HandlerTargets targets, AssignmentExpressionSyntax assignment) =>
        assignment.Ancestors().FirstOrDefault(static node => node is AnonymousFunctionExpressionSyntax or MethodDeclarationSyntax) switch
        {
            AnonymousFunctionExpressionSyntax lambda => Lambda(targets, lambda),
            MethodDeclarationSyntax method => Method(type, targets, method),
            _ => null,
        };

    private static Handled? Lambda(HandlerTargets targets, AnonymousFunctionExpressionSyntax lambda) =>
        lambda.Parent is AssignmentExpressionSyntax subscription && subscription.Right == lambda && Subscribed(targets, subscription) is { } leader
            ? new Handled(leader.Target, leader.Name, subscription.GetLocation(), Statements(lambda.Body))
            : null;

    private static Handled? Method(ClassDeclarationSyntax type, HandlerTargets targets, MethodDeclarationSyntax method)
    {
        var name = method.Identifier.ValueText;
        if (((SyntaxNode?)method.Body ?? method.ExpressionBody?.Expression) is not { } body)
        {
            return null;
        }

        if (targets.Subscriber(Event, name) is { } subscriber)
        {
            return subscriber.Name is { } shown ? new Handled(subscriber.Target, shown, subscriber.At, Statements(body)) : null;
        }

        return type.DescendantNodes().OfType<AssignmentExpressionSyntax>()
            .Where(other => other.Right is IdentifierNameSyntax identifier && identifier.Identifier.ValueText == name)
            .Select(other => Subscribed(targets, other) is { } leader ? new Handled(leader.Target, leader.Name, other.GetLocation(), Statements(body)) : null)
            .FirstOrDefault(static handled => handled is not null);
    }

    /// <summary>The viewer a <c>+=</c> subscribes to <c>ScrollChanged</c> on, by its name, when the build can name it.</summary>
    private static (HandlerTarget Target, string Name)? Subscribed(HandlerTargets targets, AssignmentExpressionSyntax subscription) =>
        subscription.IsKind(SyntaxKind.AddAssignmentExpression) && subscription.Left is MemberAccessExpressionSyntax { Name.Identifier.ValueText: Event } member
        && Name(member.Expression) is { } name && targets.Of(member.Expression) is { File: not null } target
            ? (target, name)
            : null;

    private static IReadOnlyList<SyntaxNode> Statements(SyntaxNode body) =>
        body is BlockSyntax block ? [.. block.Statements.Select(static statement => statement is ExpressionStatementSyntax expression ? (SyntaxNode)expression.Expression : statement)] : [body];

    private sealed class Handled(HandlerTarget target, string leader, Location at, IReadOnlyList<SyntaxNode> body)
    {
        public HandlerTarget Target { get; } = target;

        public string Leader { get; } = leader;

        public Location At { get; } = at;

        public IReadOnlyList<SyntaxNode> Body { get; } = body;
    }
}
