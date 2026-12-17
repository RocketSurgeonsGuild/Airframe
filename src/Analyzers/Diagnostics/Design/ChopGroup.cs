using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace Rocket.Surgery.Airframe.Analyzers.Diagnostics.Design;

/// <summary>Tokens that must each begin a line, and the construct that owns them.</summary>
internal sealed class ChopGroup
{
    /// <summary>Initializes a new instance of the <see cref="ChopGroup"/> class.</summary>
    /// <param name="owner">The list, or for a chain's dots its outermost invocation.</param>
    /// <param name="tokens">The tokens, in source order.</param>
    /// <param name="isChain">Whether the tokens are a fluent chain's dots.</param>
    public ChopGroup(SyntaxNode owner, IReadOnlyList<SyntaxToken> tokens, bool isChain)
    {
        Owner = owner;
        Tokens = tokens;
        IsChain = isChain;
    }

    /// <summary>Gets the list, or for a chain's dots its outermost invocation.</summary>
    public SyntaxNode Owner { get; }

    /// <summary>Gets the tokens, in source order.</summary>
    public IReadOnlyList<SyntaxToken> Tokens { get; }

    /// <summary>Gets a value indicating whether the tokens are a fluent chain's dots.</summary>
    public bool IsChain { get; }
}
