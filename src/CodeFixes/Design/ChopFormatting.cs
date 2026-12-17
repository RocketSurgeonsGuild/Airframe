using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Options;
using Microsoft.CodeAnalysis.Text;

namespace Rocket.Surgery.Airframe.CodeFixes.Design;

/// <summary>Formatting options and line breaks shared by the RSA2013 and RSA2017 fixes.</summary>
internal static class ChopFormatting
{
    /// <summary>
    /// Gets the formatting options for <paramref name="document"/>, resolving the EditorConfig
    /// relationships some hosts leave at their defaults.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="text">The document's text.</param>
    /// <param name="config">The document's analyzer config options.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The resolved options.</returns>
    internal static async Task<OptionSet> GetFormattingOptionsAsync(
        Document document,
        SourceText text,
        AnalyzerConfigOptions config,
        CancellationToken cancellationToken)
    {
        OptionSet options = await document.GetOptionsAsync(cancellationToken).ConfigureAwait(false);

        // The public Roslyn option adapter does not resolve indent_size=tab in every host.
        // Resolve that EditorConfig relationship explicitly rather than retaining its default 4.
        if (config.TryGetValue("tab_width", out var width) && int.TryParse(width, out var tabWidth) && tabWidth > 0)
        {
            options = options.WithChangedOption(FormattingOptions.TabSize, LanguageNames.CSharp, tabWidth);
        }

        if (config.TryGetValue("indent_size", out var size))
        {
            if (string.Equals(size, "tab", StringComparison.OrdinalIgnoreCase))
            {
                options = options.WithChangedOption(
                    FormattingOptions.IndentationSize,
                    LanguageNames.CSharp,
                    options.GetOption(FormattingOptions.TabSize, LanguageNames.CSharp));
            }
            else if (int.TryParse(size, out var indentationSize) && indentationSize > 0)
            {
                options = options.WithChangedOption(FormattingOptions.IndentationSize, LanguageNames.CSharp, indentationSize);
            }
        }

        // With no explicit EOL policy, preserve the document's convention on every platform.
        var newLine = config.TryGetValue("end_of_line", out var ending)
            ? ending.ToLowerInvariant() switch { "crlf" => "\r\n", "cr" => "\r", "lf" => "\n", _ => options.GetOption(FormattingOptions.NewLine, LanguageNames.CSharp) }
            : text.Lines.Where(line => line.EndIncludingLineBreak > line.End)
                  .Select(line => text.ToString(TextSpan.FromBounds(line.End, line.EndIncludingLineBreak)))
                  .FirstOrDefault() ?? options.GetOption(FormattingOptions.NewLine, LanguageNames.CSharp);
        options = options.WithChangedOption(FormattingOptions.NewLine, LanguageNames.CSharp, newLine);
        return options;
    }

    /// <summary>Gets the indentation <paramref name="levels"/> configured levels deeper than the line containing <paramref name="position"/>.</summary>
    /// <param name="text">The text.</param>
    /// <param name="position">A position on the anchoring line.</param>
    /// <param name="options">The formatting options.</param>
    /// <param name="levels">The number of indentation levels to add.</param>
    /// <returns>The indentation whitespace.</returns>
    internal static string ContinuationIndent(SourceText text, int position, OptionSet options, int levels = 1)
    {
        var tabSize = options.GetOption(FormattingOptions.TabSize, LanguageNames.CSharp);
        var column = IndentWidth(text, position, options) + (levels * options.GetOption(FormattingOptions.IndentationSize, LanguageNames.CSharp));
        return options.GetOption(FormattingOptions.UseTabs, LanguageNames.CSharp)
            ? new string('\t', column / tabSize) + new string(' ', column % tabSize)
            : new string(' ', column);
    }

    /// <summary>Gets the visual width of the indentation of the line containing <paramref name="position"/>.</summary>
    /// <param name="text">The text.</param>
    /// <param name="position">A position on the line.</param>
    /// <param name="options">The formatting options.</param>
    /// <returns>The width in columns, with tabs expanded to the configured tab size.</returns>
    internal static int IndentWidth(SourceText text, int position, OptionSet options)
    {
        var tabSize = options.GetOption(FormattingOptions.TabSize, LanguageNames.CSharp);
        var line = text.Lines.GetLineFromPosition(position);
        var column = 0;
        for (var index = line.Start; index < line.End; index++)
        {
            if (text[index] == '\t')
            {
                column += tabSize - (column % tabSize);
            }
            else if (text[index] == ' ')
            {
                column++;
            }
            else
            {
                break;
            }
        }

        return column;
    }

    /// <summary>Starts a new line, at <paramref name="indent"/>, before <paramref name="token"/>, keeping its trivia.</summary>
    /// <param name="token">The token.</param>
    /// <param name="indent">The indentation.</param>
    /// <param name="newLine">The line ending.</param>
    /// <returns>The token with the break.</returns>
    internal static SyntaxToken Break(SyntaxToken token, string indent, string newLine) =>
        token.WithLeadingTrivia(token.LeadingTrivia.Insert(0, SyntaxFactory.Whitespace(indent)).Insert(0, SyntaxFactory.EndOfLine(newLine)));

    /// <summary>
    /// Indents a token that already begins a line, retaining every comment, directive and existing
    /// break before it. Only the whitespace after the last line ending is replaced.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <param name="indent">The indentation.</param>
    /// <returns>The realigned token.</returns>
    internal static SyntaxToken Realign(SyntaxToken token, string indent)
    {
        var trivia = token.LeadingTrivia;
        var index = 0;
        for (var i = 0; i < trivia.Count; i++)
        {
            if (trivia[i].IsKind(SyntaxKind.EndOfLineTrivia) || trivia[i].IsDirective)
            {
                index = i + 1;
            }
        }

        if (index < trivia.Count && trivia[index].IsKind(SyntaxKind.WhitespaceTrivia))
        {
            trivia = trivia.RemoveAt(index);
        }

        return token.WithLeadingTrivia(trivia.Insert(index, SyntaxFactory.Whitespace(indent)));
    }
}
