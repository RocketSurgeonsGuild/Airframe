using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Rocket.Surgery.Airframe.Analyzers.Diagnostics.Design;

/// <summary>
/// The complete chop layout that RSA2017 reports and its fix applies, independent of line length.
/// </summary>
/// <remarks>
/// <para>
/// A list is chopped once any of its items begins a line. A chopped list puts every item on its
/// own line, and a list with two or more items directly inside a chopped list is chopped too.
/// "Directly" stops at lambda and anonymous method bodies, statements, declarations and complex
/// element initializers such as <c>{ key, value }</c>: their lists belong to another layout.
/// </para>
/// <para>
/// A fluent chain is two or more invocations linked by member access. Once any call in the chain
/// takes two or more arguments, every invoked member's <c>.</c> begins a line, including the first,
/// and every call with two or more arguments chops its arguments. Property hops such as
/// <c>commands.Keys</c> stay on the receiver's line. Conditional access (<c>?.</c>) ends a chain.
/// </para>
/// </remarks>
internal static class ChopLayout
{
    /// <summary>Gets the syntax kinds whose layout RSA2017 checks.</summary>
    internal static SyntaxKind[] Kinds { get; } =
    [
        SyntaxKind.ArgumentList,
        SyntaxKind.BracketedArgumentList,
        SyntaxKind.ParameterList,
        SyntaxKind.BracketedParameterList,
        SyntaxKind.CollectionExpression,
        SyntaxKind.ObjectInitializerExpression,
        SyntaxKind.CollectionInitializerExpression,
        SyntaxKind.ArrayInitializerExpression,
        SyntaxKind.WithInitializerExpression,
        SyntaxKind.AnonymousObjectCreationExpression,
        SyntaxKind.InvocationExpression
    ];

    /// <summary>
    /// Gets the token groups that must each begin a line for <paramref name="node"/> to comply, or
    /// nothing when it already does. A list yields one group, its items; a fluent chain yields its
    /// invoked members' dots and the arguments of each multi-argument call that no list rule covers.
    /// </summary>
    /// <param name="node">The list or invocation to check.</param>
    /// <param name="text">The text of the node's tree.</param>
    /// <returns>The groups that are not yet laid out completely.</returns>
    internal static IReadOnlyList<ChopGroup> Required(SyntaxNode node, SourceText text)
    {
        if (node is InvocationExpressionSyntax invocation)
        {
            return ChainGroups(invocation, text);
        }

        var items = Items(node);
        if (items.Count == 0)
        {
            return [];
        }

        if (IsChopped(items, text))
        {
            return items.All(item => BeginsLine(item.GetFirstToken(), text)) ? [] : [List(node, items)];
        }

        return items.Count >= 2 && ParentList(node) is { } parent && IsChopped(Items(parent), text) ? [List(node, items)] : [];
    }

    /// <summary>Gets a short name for the construct RSA2017 reports on <paramref name="node"/>.</summary>
    /// <param name="node">The reported node.</param>
    /// <returns>The construct's name.</returns>
    internal static string Describe(SyntaxNode node) => node switch
    {
        InvocationExpressionSyntax => "fluent chain",
        BaseArgumentListSyntax => "argument list",
        BaseParameterListSyntax => "parameter list",
        CollectionExpressionSyntax => "collection expression",
        AnonymousObjectCreationExpressionSyntax => "anonymous object",
        _ => "initializer"
    };

    /// <summary>
    /// Returns whether <paramref name="token"/> is the first token on its line. Only the line of the
    /// previous token's end matters, so comments or directives in between do not count as code.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <param name="text">The text of the token's tree.</param>
    /// <returns><see langword="true"/> when nothing but trivia precedes the token on its line.</returns>
    internal static bool BeginsLine(SyntaxToken token, SourceText text)
    {
        var previous = token.GetPreviousToken();
        return previous.RawKind == 0
            || text.Lines.GetLineFromPosition(previous.Span.End).LineNumber < text.Lines.GetLineFromPosition(token.SpanStart).LineNumber;
    }

    /// <summary>Gets the items of a list RSA2017 lays out, or nothing for any other node.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The list's items.</returns>
    internal static IReadOnlyList<SyntaxNode> Items(SyntaxNode node) => node switch
    {
        BaseArgumentListSyntax list => [.. list.Arguments],
        BaseParameterListSyntax list => [.. list.Parameters],
        CollectionExpressionSyntax list => [.. list.Elements],
        InitializerExpressionSyntax list when !list.IsKind(SyntaxKind.ComplexElementInitializerExpression) => [.. list.Expressions],
        AnonymousObjectCreationExpressionSyntax list => [.. list.Initializers],
        _ => []
    };

    private static bool IsChopped(IReadOnlyList<SyntaxNode> items, SourceText text) =>
        items.Any(item => BeginsLine(item.GetFirstToken(), text));

    private static ChopGroup List(SyntaxNode node, IReadOnlyList<SyntaxNode> items) =>
        new(node, items.Select(item => item.GetFirstToken()).ToArray(), isChain: false);

    private static SyntaxNode? ParentList(SyntaxNode node)
    {
        for (var ancestor = node.Parent; ancestor != null; ancestor = ancestor.Parent)
        {
            if (ancestor is AnonymousFunctionExpressionSyntax or StatementSyntax or MemberDeclarationSyntax
                || ancestor.IsKind(SyntaxKind.ComplexElementInitializerExpression))
            {
                return null;
            }

            if (Items(ancestor).Count > 0 || ancestor is BaseArgumentListSyntax or BaseParameterListSyntax)
            {
                return ancestor;
            }
        }

        return null;
    }

    private static IReadOnlyList<ChopGroup> ChainGroups(InvocationExpressionSyntax invocation, SourceText text)
    {
        // Report a chain once, on its outermost invocation.
        for (SyntaxNode current = invocation; IsLink(current, out var parent); current = parent)
        {
            if (parent is InvocationExpressionSyntax)
            {
                return [];
            }
        }

        var calls = Calls(invocation);
        if (calls == null || calls.Count < 2 || !calls.Any(call => call.ArgumentList.Arguments.Count >= 2))
        {
            return [];
        }

        List<ChopGroup> groups = [];
        var dots = calls
           .Select(call => call.Expression)
           .OfType<MemberAccessExpressionSyntax>()
           .Select(member => member.OperatorToken)
           .Reverse()
           .ToArray();
        if (dots.Any(dot => !BeginsLine(dot, text)))
        {
            groups.Add(new ChopGroup(invocation, dots, isChain: true));
        }

        // A partially chopped argument list, or one directly inside a chopped list, is the list
        // rule's report already; the chain only adds the multi-argument calls still on one line.
        foreach (var call in calls.AsEnumerable().Reverse())
        {
            var list = call.ArgumentList;
            var items = Items(list);
            if (items.Count >= 2
                && !IsChopped(items, text)
                && !(ParentList(list) is { } parent && IsChopped(Items(parent), text)))
            {
                groups.Add(List(list, items));
            }
        }

        return groups;
    }

    // Returns null for the tail of a conditional access, which this layout leaves alone.
    private static List<InvocationExpressionSyntax>? Calls(InvocationExpressionSyntax outermost)
    {
        List<InvocationExpressionSyntax> calls = [];
        ExpressionSyntax? current = outermost;
        while (current != null)
        {
            switch (current)
            {
                case InvocationExpressionSyntax call:
                    calls.Add(call);
                    current = call.Expression;
                    break;
                case MemberAccessExpressionSyntax member when member.IsKind(SyntaxKind.SimpleMemberAccessExpression):
                    current = member.Expression;
                    break;
                case MemberBindingExpressionSyntax:
                    return null;
                default:
                    current = null;
                    break;
            }
        }

        return calls;
    }

    private static bool IsLink(SyntaxNode node, out SyntaxNode parent)
    {
        parent = node.Parent!;
        return node.Parent switch
        {
            MemberAccessExpressionSyntax member => member.Expression == node && member.IsKind(SyntaxKind.SimpleMemberAccessExpression),
            InvocationExpressionSyntax call => call.Expression == node,
            _ => false
        };
    }
}
