using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Options;
using Microsoft.CodeAnalysis.Text;
using Rocket.Surgery.Airframe.Analyzers;
using Rocket.Surgery.Airframe.Analyzers.Diagnostics.Design;

namespace Rocket.Surgery.Airframe.CodeFixes.Design;

/// <summary>Chops RSA2017 lists and fluent chains completely, preserving their tokens and comments.</summary>
[Shared]
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(Rsa2017Fix))]
public sealed class Rsa2017Fix : CodeFixProvider
{
    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds => [Descriptions.RSA2017.Id];

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => FixAll;

    /// <inheritdoc/>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        // Compute the edit before offering it, so a construct the formatter will not change never
        // produces a no-op action that dotnet format keeps attempting.
        var changed = await ChopAsync(context.Document, context.Diagnostics, context.CancellationToken).ConfigureAwait(false);
        var before = await context.Document.GetTextAsync(context.CancellationToken).ConfigureAwait(false);
        var after = await changed.GetTextAsync(context.CancellationToken).ConfigureAwait(false);
        if (before.ContentEquals(after))
        {
            return;
        }

        context.RegisterCodeFix(CodeAction.Create(Title, _ => Task.FromResult(changed), Title), context.Diagnostics);
    }

    internal static async Task<Document> ChopAsync(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root == null || diagnostics.IsEmpty)
        {
            return document;
        }

        var scope = new SyntaxAnnotation();
        var nodes = diagnostics
           .Select(diagnostic => root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true))
           .Distinct();
        root = root.ReplaceNodes(nodes, (original, rewritten) => rewritten.WithAdditionalAnnotations(scope));
        document = document.WithSyntaxRoot(root);

        var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        var config = document.Project.AnalyzerOptions.AnalyzerConfigOptionsProvider.GetOptions(root.SyntaxTree);
        var options = await ChopFormatting.GetFormattingOptionsAsync(document, text, config, cancellationToken).ConfigureAwait(false);
        return await CompleteAsync(document, scope, options, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Chops every construct inside the nodes annotated with <paramref name="scope"/> until it
    /// matches <see cref="ChopLayout"/>. Each pass breaks only the outermost incomplete constructs,
    /// then formats, so a nested list or a chain's arguments indent from their final line.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="scope">The annotation marking the nodes to complete.</param>
    /// <param name="options">The formatting options.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The completed document.</returns>
    internal static async Task<Document> CompleteAsync(Document document, SyntaxAnnotation scope, OptionSet options, CancellationToken cancellationToken)
    {
        var newLine = options.GetOption(FormattingOptions.NewLine, LanguageNames.CSharp);
        for (var pass = 0; pass < MaxPasses; pass++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var root = (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!;
            var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
            var scopes = root.GetAnnotatedNodes(scope).ToArray();
            var pending = scopes
               .SelectMany(node => node.DescendantNodesAndSelf())
               .Distinct()
               .Select(node => (Node: node, Groups: ChopLayout.Required(node, text)))
               .Where(candidate => candidate.Groups.Count > 0)
               .ToArray();
            if (pending.Length == 0)
            {
                return document;
            }

            var incomplete = new HashSet<SyntaxNode>(pending.Select(candidate => candidate.Node));
            var groups = pending
               .Where(candidate => !candidate.Node.Ancestors().Any(incomplete.Contains))
               .SelectMany(candidate => candidate.Groups.Any(group => group.IsChain)
                    ? candidate.Groups.Where(group => group.IsChain)
                    : candidate.Groups);

            // A chain's dots indent from its receiver's line, a list's items from its opening
            // delimiter's line. Items already on their own line move to the same column.
            var edits = new Dictionary<SyntaxToken, (string Indent, bool Break)>();
            foreach (var group in groups)
            {
                var anchor = group.IsChain ? group.Owner.GetFirstToken().SpanStart : group.Owner.SpanStart;
                var indent = ChopFormatting.ContinuationIndent(text, anchor, options, Levels(group, text, options));
                foreach (var token in group.Tokens.Where(token => !edits.ContainsKey(token)))
                {
                    edits[token] = (indent, !ChopLayout.BeginsLine(token, text));
                }
            }

            root = root.ReplaceTokens(edits.Keys, (original, rewritten) => edits[original].Break
                ? ChopFormatting.Break(rewritten, edits[original].Indent, newLine)
                : ChopFormatting.Realign(rewritten, edits[original].Indent));
            var spans = root.GetAnnotatedNodes(scope).Select(FormattingSpan).ToArray();
            var changed = await Formatter.FormatAsync(document.WithSyntaxRoot(root), spans, options, cancellationToken).ConfigureAwait(false);
            if ((await changed.GetTextAsync(cancellationToken).ConfigureAwait(false)).ContentEquals(text))
            {
                return document;
            }

            document = changed;
        }

        return document;
    }

    // A chain head's arguments go one level deeper than the chain's dots, so the arguments of
    // `Section(` never share a column with the `.Select` that follows them.
    private static int Levels(ChopGroup group, SourceText text, OptionSet options)
    {
        var next = group.Owner.GetLastToken().GetNextToken();
        if (group.IsChain
            || !next.IsKind(SyntaxKind.DotToken)
            || next.Parent is not MemberAccessExpressionSyntax
            || !ChopLayout.BeginsLine(next, text))
        {
            return 1;
        }

        var items = ChopFormatting.IndentWidth(text, group.Owner.SpanStart, options) + options.GetOption(FormattingOptions.IndentationSize, LanguageNames.CSharp);
        return items <= ChopFormatting.IndentWidth(text, next.SpanStart, options) ? 2 : 1;
    }

    // A multiline signature also changes the formatter's placement of its body brace.
    private static TextSpan FormattingSpan(SyntaxNode node)
    {
        var next = node.GetLastToken().GetNextToken();
        var end = node is BaseParameterListSyntax && next.IsKind(SyntaxKind.OpenBraceToken) ? next.Span.End : node.Span.End;
        return TextSpan.FromBounds(node.SpanStart, end);
    }

    private const string Title = "Chop construct";

    // Each pass completes at least one nesting level; deeper nesting than this is not real code.
    private const int MaxPasses = 32;

    // Per-document fixing avoids BatchFixer's overlapping edits when one construct nests another.
    private static readonly FixAllProvider FixAll = FixAllProvider.Create(
        async (context, document, diagnostics) => await ChopAsync(document, diagnostics, context.CancellationToken).ConfigureAwait(false));
}
