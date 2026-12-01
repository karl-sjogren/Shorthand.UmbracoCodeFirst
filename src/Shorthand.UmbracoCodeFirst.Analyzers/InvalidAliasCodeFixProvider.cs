using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(InvalidAliasCodeFixProvider)), Shared]
public sealed class InvalidAliasCodeFixProvider : CodeFixProvider {
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CodeFirstDiagnosticIds.InvalidAlias];

    public override FixAllProvider? GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context) {
        var diagnostic = context.Diagnostics.FirstOrDefault();
        if(diagnostic is null) {
            return;
        }

        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken)
            .ConfigureAwait(false);
        var node = root?.FindNode(diagnostic.Location.SourceSpan);
        if(node is null) {
            return;
        }

        var literalExpression = node as LiteralExpressionSyntax
            ?? node.FirstAncestorOrSelf<LiteralExpressionSyntax>();
        if(literalExpression?.Token.Value is not string invalidAlias) {
            return;
        }

        var sanitizedAlias = CodeFirstAnalyzerHelpers.ToAlias(invalidAlias);
        if(string.IsNullOrEmpty(sanitizedAlias) || sanitizedAlias == invalidAlias) {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                $"Change alias to '{sanitizedAlias}'",
                cancellationToken => ReplaceAliasAsync(
                    context.Document, literalExpression, sanitizedAlias, cancellationToken),
                nameof(InvalidAliasCodeFixProvider)),
            diagnostic);
    }

    private static async Task<Document> ReplaceAliasAsync(
            Document document,
            LiteralExpressionSyntax literalExpression,
            string newAlias,
            CancellationToken cancellationToken) {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if(root is null) {
            return document;
        }

        var newLiteral = SyntaxFactory.LiteralExpression(
            SyntaxKind.StringLiteralExpression,
            SyntaxFactory.Literal(newAlias));

        var newRoot = root.ReplaceNode(literalExpression, newLiteral);
        return document.WithSyntaxRoot(newRoot);
    }
}
