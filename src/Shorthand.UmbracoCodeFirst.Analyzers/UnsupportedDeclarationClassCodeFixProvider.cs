using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>
/// Fixes the generator diagnostic UCF135 when a declaration class is only internal or file-local, by making every
/// partial declaration of it public. A nested or generic declaration class needs restructuring, so it gets no fix.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UnsupportedDeclarationClassCodeFixProvider)), Shared]
public sealed class UnsupportedDeclarationClassCodeFixProvider : CodeFixProvider {
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CodeFirstDiagnosticIds.UnsupportedDeclarationClass];

    public override FixAllProvider? GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context) {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if(root is null) {
            return;
        }

        foreach(var diagnostic in context.Diagnostics) {
            if(!diagnostic.Properties.TryGetValue(CodeFirstDiagnosticConstants.UnsupportedDeclarationReasonProperty, out var reason)
                || reason is not (CodeFirstDiagnosticConstants.UnsupportedDeclarationNotPublic
                    or CodeFirstDiagnosticConstants.UnsupportedDeclarationFileLocal)
                || root.FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<ClassDeclarationSyntax>() is not { } declaration) {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create(
                    "Make the class public",
                    cancellationToken => MakePublicAsync(context.Document, declaration, cancellationToken),
                    nameof(UnsupportedDeclarationClassCodeFixProvider)),
                diagnostic);
        }
    }

    private static async Task<Solution> MakePublicAsync(
            Document document,
            ClassDeclarationSyntax declaration,
            CancellationToken cancellationToken) {
        var solution = document.Project.Solution;
        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        var declarations = semanticModel?.GetDeclaredSymbol(declaration, cancellationToken) is INamedTypeSymbol symbol
            ? symbol.DeclaringSyntaxReferences
                .Select(reference => reference.GetSyntax(cancellationToken))
                .OfType<ClassDeclarationSyntax>()
                .ToArray()
            : [declaration];

        // A partial part without an access modifier takes the others' accessibility, so only parts that state one
        // are changed; when none does, the diagnosed declaration gets the modifier.
        var withAccessibility = declarations.Where(HasAccessibility).ToArray();
        var targets = withAccessibility.Length > 0 ? withAccessibility : [declaration];
        foreach(var group in targets.GroupBy(static target => target.SyntaxTree)) {
            if(solution.GetDocument(group.Key) is not { } targetDocument
                || await targetDocument.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false) is not { } root) {
                continue;
            }

            solution = solution.WithDocumentSyntaxRoot(
                targetDocument.Id,
                root.ReplaceNodes(group, static (_, rewritten) => MakePublic(rewritten)));
        }

        return solution;
    }

    private static bool HasAccessibility(ClassDeclarationSyntax declaration) =>
        declaration.Modifiers.Any(IsAccessibilityModifier);

    private static bool IsAccessibilityModifier(SyntaxToken modifier) =>
        modifier.Kind() is SyntaxKind.PublicKeyword or SyntaxKind.InternalKeyword or SyntaxKind.PrivateKeyword
            or SyntaxKind.ProtectedKeyword or SyntaxKind.FileKeyword;

    private static ClassDeclarationSyntax MakePublic(ClassDeclarationSyntax declaration) {
        var modifiers = declaration.Modifiers;
        if(modifiers.Count == 0) {
            // The keyword carries the declaration's indentation; move it to the new modifier.
            return declaration
                .WithModifiers(SyntaxFactory.TokenList(SyntaxFactory.Token(
                    declaration.Keyword.LeadingTrivia, SyntaxKind.PublicKeyword, SyntaxFactory.TriviaList(SyntaxFactory.Space))))
                .WithKeyword(declaration.Keyword.WithLeadingTrivia());
        }

        var leadingTrivia = modifiers[0].LeadingTrivia;
        var remaining = modifiers.Where(static modifier => !IsAccessibilityModifier(modifier)).ToList();
        if(remaining.Count > 0) {
            remaining[0] = remaining[0].WithLeadingTrivia();
        }

        var publicKeyword = SyntaxFactory.Token(leadingTrivia, SyntaxKind.PublicKeyword, SyntaxFactory.TriviaList(SyntaxFactory.Space));
        return declaration.WithModifiers(SyntaxFactory.TokenList([publicKeyword, .. remaining]));
    }
}
