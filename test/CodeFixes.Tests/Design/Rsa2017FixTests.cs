using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;
using Rocket.Surgery.Airframe.Analyzers.Diagnostics.Design;
using Rocket.Surgery.Airframe.CodeFixes.Design;
using static Rocket.Surgery.Airframe.CodeFixes.Tests.Design.Rsa2013WrappingTests;

namespace Rocket.Surgery.Airframe.CodeFixes.Tests.Design;

public class Rsa2017FixTests
{
    [Theory]
    [ClassData(typeof(ChopCases))]
    public async Task GivenIncompleteChop_WhenFixed_ThenEveryItemAndCallHasItsOwnLine(string name, string body, string expected, string newLine)
    {
        // Given
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, Wrap(body).ReplaceLineEndings(newLine), Margin);
        var diagnostics = await Rsa2017DiagnosticsAsync(document);
        diagnostics.Should().NotBeEmpty(name);
        var original = (await document.GetSyntaxRootAsync())!;

        // When
        var changed = await Rsa2017Fix.ChopAsync(document, diagnostics, CancellationToken.None);

        // Then
        (await changed.GetTextAsync()).ToString().Should().Be(Wrap(expected).ReplaceLineEndings(newLine), name);
        (await Rsa2017DiagnosticsAsync(changed)).Should().BeEmpty(name);
        var root = (await changed.GetSyntaxRootAsync())!;
        root.DescendantTokens().Select(token => (token.RawKind, token.Text)).Should()
           .Equal(original.DescendantTokens().Select(token => (token.RawKind, token.Text)));
        root.DescendantTrivia().Where(CommentTrivia.IsCommentOrDoc).Select(trivia => trivia.ToFullString()).Should()
           .Equal(original.DescendantTrivia().Where(CommentTrivia.IsCommentOrDoc).Select(trivia => trivia.ToFullString()));
    }

    [Theory]
    [ClassData(typeof(ChopCases))]
    public async Task GivenCompleteChop_WhenAnalyzedAgain_ThenNoFixIsOffered(string name, string body, string expected, string newLine)
    {
        // Given
        _ = body;
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, Wrap(expected).ReplaceLineEndings(newLine), Margin);

        // When
        var diagnostics = await Rsa2017DiagnosticsAsync(document);

        // Then
        diagnostics.Should().BeEmpty(name);
    }

    [Fact]
    public async Task GivenSeveralConstructs_WhenFixedAll_ThenOneActionCompletesEveryConstruct()
    {
        // Given
        using var workspace = new AdhocWorkspace();
        var body = "        resolver.Resolve(first, second).Returns(value);\n        Run(\n            first, second);";
        var document = CreateDocument(workspace, Wrap(body), Margin);
        var diagnostics = await Rsa2017DiagnosticsAsync(document);
        diagnostics.Should().HaveCount(2);
        var actions = new System.Collections.Generic.List<CodeAction>();
        var fix = new Rsa2017Fix();
        await fix.RegisterCodeFixesAsync(new CodeFixContext(document, diagnostics[0], (action, _) => actions.Add(action), CancellationToken.None));
        var context = new FixAllContext(
            document,
            fix,
            FixAllScope.Document,
            actions.Single().EquivalenceKey,
            [Rocket.Surgery.Airframe.Analyzers.Descriptions.RSA2017.Id],
            new Provider(diagnostics),
            CancellationToken.None);

        // When
        var action = await fix.GetFixAllProvider().GetFixAsync(context);
        var operations = await action!.GetOperationsAsync(CancellationToken.None);
        var changed = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetDocument(document.Id)!;

        // Then
        (await changed.GetTextAsync()).ToString().Should().Be(Wrap(
            "        resolver\n            .Resolve(\n                first,\n                second)\n            .Returns(value);\n        Run(\n            first,\n            second);"));
    }

    [Fact]
    public async Task GivenTabIndentation_WhenFixed_ThenNewLinesUseTabs()
    {
        // Given
        using var workspace = new AdhocWorkspace();
        var source = "class Example\n{\n\tvoid Run()\n\t{\n\t\tresolver.Resolve(first, second).Returns(value);\n\t}\n}\n";
        var document = CreateDocument(workspace, source, Margin + "indent_style = tab\nindent_size = tab\ntab_width = 4\n");
        var diagnostics = await Rsa2017DiagnosticsAsync(document);

        // When
        var changed = await Rsa2017Fix.ChopAsync(document, diagnostics, CancellationToken.None);

        // Then
        (await changed.GetTextAsync()).ToString().Should().Be(
            "class Example\n{\n\tvoid Run()\n\t{\n\t\tresolver\n\t\t\t.Resolve(\n\t\t\t\tfirst,\n\t\t\t\tsecond)\n\t\t\t.Returns(value);\n\t}\n}\n");
    }

    [Fact]
    public async Task GivenSuppressedRsa2017_WhenRsa2013Wraps_ThenOnlyTheLongLineIsChopped()
    {
        // Given
        using var workspace = new AdhocWorkspace();
        var body = "        Run(Defaults(First(), Second()), Other(1, 2), Last(), Final());";
        var document = CreateDocument(workspace, Wrap(body), "max_line_length = 60\ndotnet_diagnostic.RSA2017.severity = none\n");
        var diagnostics = await DiagnosticsAsync(document);

        // When
        var changed = await Rsa2013Fix.WrapAsync(document, diagnostics, CancellationToken.None);

        // Then
        (await changed.GetTextAsync()).ToString().Should().Be(Wrap(
            "        Run(\n            Defaults(First(), Second()),\n            Other(1, 2),\n            Last(),\n            Final());"));
    }

    [Fact]
    public async Task GivenNestedLists_WhenRsa2013Wraps_ThenOneActionChopsTheNestedLists()
    {
        // Given
        using var workspace = new AdhocWorkspace();
        var body = "        Run(Defaults(First(), Second()), Other(1, 2), Last(), Final());";
        var document = CreateDocument(workspace, Wrap(body), "max_line_length = 60\n");
        var diagnostics = await DiagnosticsAsync(document);

        // When
        var changed = await Rsa2013Fix.WrapAsync(document, diagnostics, CancellationToken.None);

        // Then
        (await changed.GetTextAsync()).ToString().Should().Be(Wrap(
            "        Run(\n            Defaults(\n                First(),\n                Second()),\n            Other(\n                1,\n                2),\n            Last(),\n            Final());"));
        (await DiagnosticsAsync(changed)).Should().BeEmpty();
        (await Rsa2017DiagnosticsAsync(changed)).Should().BeEmpty();
    }

    private const string Margin = "max_line_length = 160\n";

    private static string Wrap(string body) => "class Example\n{\n    async Task Run()\n    {\n" + body + "\n    }\n}\n";

    private static async Task<ImmutableArray<Diagnostic>> Rsa2017DiagnosticsAsync(Document document)
    {
        var compilation = (await document.Project.GetCompilationAsync())!;
        return await compilation.WithAnalyzers([new Rsa2017()], document.Project.AnalyzerOptions).GetAnalyzerDiagnosticsAsync();
    }

    public sealed class ChopCases : TheoryData<string, string, string, string>
    {
        public ChopCases()
        {
            foreach (var newLine in new[] { "\n", "\r\n" })
            {
                Add(
                    "nested call in a chopped collection",
                    """
                            var exitCode = await CliHost.RunAsync(
                                [],
                                [
                                    new LicensingFeatureRegistrar(),
                                    new EventsFeatureRegistrar(),
                                    Defaults(Substitute.For<IEventInspectionQuery>(), Substitute.For<IReplayRequestIntake>(), Substitute.For<IEventIdCodec>()),
                                ],
                                Redirected, NoConfiguration, output, TextWriter.Null);
                    """,
                    """
                            var exitCode = await CliHost.RunAsync(
                                [],
                                [
                                    new LicensingFeatureRegistrar(),
                                    new EventsFeatureRegistrar(),
                                    Defaults(
                                        Substitute.For<IEventInspectionQuery>(),
                                        Substitute.For<IReplayRequestIntake>(),
                                        Substitute.For<IEventIdCodec>()),
                                ],
                                Redirected,
                                NoConfiguration,
                                output,
                                TextWriter.Null);
                    """,
                    newLine);
                Add(
                    "fluent chain with a multi-argument call",
                    "        resolver.Resolve(Arg.Any<ResolvedConfigPath>(), Arg.Any<EventStoreAccess>(), Arg.Any<CancellationToken>()).Returns(resolution.Value);",
                    """
                            resolver
                                .Resolve(
                                    Arg.Any<ResolvedConfigPath>(),
                                    Arg.Any<EventStoreAccess>(),
                                    Arg.Any<CancellationToken>())
                                .Returns(resolution.Value);
                    """,
                    newLine);
                Add(
                    "partially chopped chain",
                    """
                            var commands = Section(output.ToString(), "COMMANDS:")
                                .Select(static line => line)
                                .ToDictionary(static parts => parts[0], static parts => parts);
                    """,
                    """
                            var commands = Section(
                                    output.ToString(),
                                    "COMMANDS:")
                                .Select(static line => line)
                                .ToDictionary(
                                    static parts => parts[0],
                                    static parts => parts);
                    """,
                    newLine);
                Add(
                    "comments between items",
                    "        Run(\n            first, /* keep */ second, // tail\n            third);",
                    "        Run(\n            first, /* keep */\n            second, // tail\n            third);",
                    newLine);
            }
        }
    }

    private sealed class Provider(ImmutableArray<Diagnostic> diagnostics) : FixAllContext.DiagnosticProvider
    {
        public override Task<System.Collections.Generic.IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<System.Collections.Generic.IEnumerable<Diagnostic>>(diagnostics);

        public override Task<System.Collections.Generic.IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken) =>
            Task.FromResult<System.Collections.Generic.IEnumerable<Diagnostic>>(diagnostics);

        public override Task<System.Collections.Generic.IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<System.Collections.Generic.IEnumerable<Diagnostic>>([]);
    }
}
