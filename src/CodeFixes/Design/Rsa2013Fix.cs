using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Options;
using Microsoft.CodeAnalysis.Text;
using Rocket.Surgery.Airframe.Analyzers;
using Rocket.Surgery.Airframe.Analyzers.Diagnostics.Design;

namespace Rocket.Surgery.Airframe.CodeFixes.Design;

/// <summary>Wraps RSA2013 lines to a stable layout, preserving their tokens and comments.</summary>
[Shared]
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(Rsa2013Fix))]
public class Rsa2013Fix : CodeFixProvider
{
    /// <inheritdoc/>
    public sealed override ImmutableArray<string> FixableDiagnosticIds => [RSA2013.Id];

    /// <inheritdoc/>
    public sealed override FixAllProvider GetFixAllProvider() => FixAll;

    /// <inheritdoc/>
    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        // Compute the complete edit before offering it. Unbreakable literals and signatures
        // must not produce no-op actions that dotnet format will keep attempting.
        var changed = await WrapAsync(context.Document, context.Diagnostics, context.CancellationToken).ConfigureAwait(false);
        var before = await context.Document.GetTextAsync(context.CancellationToken).ConfigureAwait(false);
        var after = await changed.GetTextAsync(context.CancellationToken).ConfigureAwait(false);
        if (before.ContentEquals(after))
        {
            return;
        }

        context.RegisterCodeFix(CodeAction.Create(Title, _ => Task.FromResult(changed), Title), context.Diagnostics);
    }

    internal static async Task<Document> WrapAsync(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root == null || diagnostics.IsEmpty)
        {
            return document;
        }

        var config = document.Project.AnalyzerOptions.AnalyzerConfigOptionsProvider.GetOptions(root.SyntaxTree);

        // RSA2013's location begins exactly at the margin. Some hosts supply analyzer options
        // only during analysis, so the diagnostic also carries the limit when options are absent.
        var limit = diagnostics.Min(diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Character);
        if (config.TryGetValue("max_line_length", out var value) && (!int.TryParse(value, out limit) || limit <= 0))
        {
            return document;
        }

        var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        var options = await ChopFormatting.GetFormattingOptionsAsync(document, text, config, cancellationToken).ConfigureAwait(false);
        var newLine = options.GetOption(FormattingOptions.NewLine, LanguageNames.CSharp);
        var operatorsAtEnd = config.TryGetValue("dotnet_style_operator_placement_when_wrapping", out var placement)
                         && placement.Split(':')[0].Trim() == "end_of_line";
        var lines = new HashSet<int>(diagnostics.Select(diagnostic => text.Lines.GetLineFromPosition(diagnostic.Location.SourceSpan.Start).LineNumber));
        var eligible = new SyntaxAnnotation();
        var wrapped = new SyntaxAnnotation();
        var selected = new SyntaxAnnotation();
        var tokens = root.DescendantTokens().Where(token => lines.Contains(text.Lines.GetLineFromPosition(token.SpanStart).LineNumber));
        root = root.ReplaceTokens(tokens, (original, rewritten) => rewritten.WithAdditionalAnnotations(eligible));
        var selectedTargets = lines
           .SelectMany(number => LineChopper.Targets(root, text, text.Lines[number], eligible, wrapped, operatorsAtEnd))
           .Distinct()
           .ToArray();
        if (selectedTargets.Length == 0)
        {
            return document;
        }

        var formattingSpans = selectedTargets.Select(LineChopper.FormattingSpan)
           .Select(span => TextSpan.FromBounds(text.Lines.GetLineFromPosition(span.Start).Start, span.End))
           .Distinct().ToArray();
        root = root.ReplaceTokens(selectedTargets, (original, rewritten) => rewritten.WithAdditionalAnnotations(selected));

        // Normalize the owning construct before measuring its indentation. A diagnostic on a
        // continuation line alone can otherwise retain the declaration's old indentation level.
        document = await Formatter.FormatAsync(document.WithSyntaxRoot(root), formattingSpans, options, cancellationToken).ConfigureAwait(false);

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            root = (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!;
            text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
            var comments = root.DescendantTrivia(descendIntoTrivia: true).Where(CommentTrivia.IsCommentOrDoc).ToList();

            // Finish every selected boundary even if initial formatting shortened the line.
            // Moving a body brace alone must not turn a parameter chop into a partial edit.
            var targets = root.GetAnnotatedTokens(selected).Where(token => !token.HasAnnotation(wrapped))
               .Concat(LineLength.Measure(text, comments, limit)
                   .SelectMany(line => LineChopper.Targets(root, text, text.Lines.GetLineFromPosition(line.Span.Start), eligible, wrapped, operatorsAtEnd)))
               .Distinct()
               .ToArray();
            if (targets.Length == 0)
            {
                return await CompleteAsync(document, root, wrapped, options, cancellationToken).ConfigureAwait(false);
            }

            // Keep every existing trivia, including comma comments, block comments and directives.
            // Roslyn preserves continuation indentation, so seed each new line from the current
            // construct plus one configured indentation level before formatting the affected spans.
            var breaks = new SyntaxAnnotation();
            var existingLineStarts = LineChopper.ExistingLineStarts(targets, text, eligible);
            root = root.ReplaceTokens(targets.Concat(existingLineStarts).Distinct(), (original, rewritten) =>
            {
                var indent = ChopFormatting.ContinuationIndent(text, LineChopper.IndentationAnchor(original), options);

                // The first item may already be on a new line. Align it with the items being
                // chopped, retaining all intervening comments and existing breaks.
                return (targets.Contains(original) ? ChopFormatting.Break(rewritten, indent, newLine) : ChopFormatting.Realign(rewritten, indent))
                   .WithAdditionalAnnotations(wrapped, breaks);
            });
            var spans = root.GetAnnotatedTokens(breaks)
               .Select(LineChopper.FormattingSpan);
            document = await Formatter.FormatAsync(document.WithSyntaxRoot(root), spans, options, cancellationToken).ConfigureAwait(false);
        }
    }

    // Finish what the wrap started: a chopped list's nested lists and a chain with a multi-argument
    // call take RSA2017's complete layout in the same action, unless RSA2017 is switched off.
    private static async Task<Document> CompleteAsync(
        Document document,
        SyntaxNode root,
        SyntaxAnnotation wrapped,
        OptionSet options,
        CancellationToken cancellationToken)
    {
        if (await IsSuppressedAsync(document, root.SyntaxTree, RSA2017.Id, cancellationToken).ConfigureAwait(false))
        {
            return document;
        }

        var scopes = root.GetAnnotatedTokens(wrapped).Select(CompletionScope).Distinct().ToArray();
        if (scopes.Length == 0)
        {
            return document;
        }

        var scope = new SyntaxAnnotation();
        root = root.ReplaceNodes(scopes, (original, rewritten) => rewritten.WithAdditionalAnnotations(scope));
        return await Rsa2017Fix.CompleteAsync(document.WithSyntaxRoot(root), scope, options, cancellationToken).ConfigureAwait(false);
    }

    // The wrapped construct, widened to the fluent chain it belongs to so the chain's dots and
    // arguments are completed together.
    private static SyntaxNode CompletionScope(SyntaxToken token)
    {
        var node = LineChopper.Construct(token);
        if (node is BaseArgumentListSyntax && node.Parent is InvocationExpressionSyntax invocation)
        {
            node = invocation;
        }

        while ((node.Parent is MemberAccessExpressionSyntax member && member.Expression == node)
               || (node.Parent is InvocationExpressionSyntax call && call.Expression == node))
        {
            node = node.Parent;
        }

        return node;
    }

    // dotnet_diagnostic severities reach the compilation's tree options, not the analyzer options.
    private static async Task<bool> IsSuppressedAsync(Document document, SyntaxTree tree, string id, CancellationToken cancellationToken)
    {
        var options = (await document.Project.GetCompilationAsync(cancellationToken).ConfigureAwait(false))?.Options ?? document.Project.CompilationOptions;
        if (options?.SyntaxTreeOptionsProvider is { } provider && provider.TryGetDiagnosticValue(tree, id, cancellationToken, out var report))
        {
            return report == ReportDiagnostic.Suppress;
        }

        return options?.SpecificDiagnosticOptions.TryGetValue(id, out report) == true && report == ReportDiagnostic.Suppress;
    }

    private const string Title = "Chop line";

    // Per-document fixing avoids BatchFixer's overlapping edits when several long lines belong
    // to the same expression. The callback consumes only diagnostics supplied by the host, so
    // suppressed lines and documents outside the selected Fix All scope remain untouched.
    private static readonly FixAllProvider FixAll = FixAllProvider.Create(
        async (context, document, diagnostics) => await WrapAsync(document, diagnostics, context.CancellationToken).ConfigureAwait(false));
}
