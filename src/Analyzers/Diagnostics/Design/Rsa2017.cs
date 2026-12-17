using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using static Rocket.Surgery.Airframe.Analyzers.Descriptions;

namespace Rocket.Surgery.Airframe.Analyzers.Diagnostics.Design;

/// <summary>
/// Represents a diagnostic for <see cref="Descriptions.RSA2017"/>.
/// </summary>
/// <remarks>
/// RSA2013 measures length; this rule checks shape. A chopped list that still shares a line
/// between items, a short list left on one line inside a chopped list, or a fluent chain with a
/// multi-argument call kept on one line all fit the margin, so RSA2013 never sees them.
/// See <see cref="ChopLayout"/> for the layout.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class Rsa2017 : Rsa2000
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [RSA2017];

    /// <inheritdoc/>
    protected override void Analyze(SyntaxNodeAnalysisContext context)
    {
        var text = context.Node.SyntaxTree.GetText(context.CancellationToken);
        if (ChopLayout.Required(context.Node, text).Count == 0)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(RSA2017, context.Node.GetLocation(), ChopLayout.Describe(context.Node)));
    }

    /// <inheritdoc/>
    protected override SyntaxKind[] GetSyntaxKind() => ChopLayout.Kinds;
}
