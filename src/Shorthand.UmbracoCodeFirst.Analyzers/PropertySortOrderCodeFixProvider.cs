using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(PropertySortOrderCodeFixProvider)), Shared]
public sealed class PropertySortOrderCodeFixProvider : CodeFixProvider {
    internal const string ReorderKey = nameof(PropertySortOrderCodeFixProvider) + ".Reorder";
    internal const string RenumberKey = nameof(PropertySortOrderCodeFixProvider) + ".Renumber";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CodeFirstDiagnosticIds.PropertySortOrderMismatch];

    // Each group gets at most one diagnostic, and fixes for different groups touch different members and arguments.
    public override FixAllProvider? GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context) {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if(root is null) {
            return;
        }

        foreach(var diagnostic in context.Diagnostics) {
            var group = await PropertySortOrderCodeFixHelpers.FindGroupAsync(context.Document, diagnostic, context.CancellationToken)
                .ConfigureAwait(false);
            if(group is null || !PropertySortOrderCodeFixHelpers.IsInDocument(group, root)) {
                continue;
            }

            if(TryGetDeclarations(group, out var typeDeclaration, out var declarations)) {
                context.RegisterCodeFix(
                    CodeAction.Create(
                        "Reorder properties by sort order",
                        _ => Task.FromResult(context.Document.WithSyntaxRoot(Reorder(root, group, typeDeclaration, declarations))),
                        ReorderKey),
                    diagnostic);
            }

            context.RegisterCodeFix(
                CodeAction.Create(
                    PropertySortOrderCodeFixHelpers.RenumberTitle,
                    cancellationToken => PropertySortOrderCodeFixHelpers.RenumberAsync(context.Document, group, cancellationToken),
                    RenumberKey),
                diagnostic);
        }
    }

    // Moving properties is only safe when they are all members of the same type declaration.
    private static bool TryGetDeclarations(
            PropertySortOrderGroup group,
            out TypeDeclarationSyntax typeDeclaration,
            out ImmutableArray<PropertyDeclarationSyntax> declarations) {
        typeDeclaration = null!;
        declarations = [
            .. group.Entries
                .Select(static entry => entry.Attribute.FirstAncestorOrSelf<PropertyDeclarationSyntax>())
                .OfType<PropertyDeclarationSyntax>()
        ];
        if(declarations.Length != group.Entries.Length
            || declarations[0].Parent is not TypeDeclarationSyntax parent
            || declarations.Any(declaration => declaration.Parent != parent)) {
            return false;
        }

        typeDeclaration = parent;
        return true;
    }

    // The properties keep the member slots they occupy, so other members stay where they are. Attributes and comments
    // move with each property, while the blank lines before each slot stay with the slot.
    private static SyntaxNode Reorder(
            SyntaxNode root,
            PropertySortOrderGroup group,
            TypeDeclarationSyntax typeDeclaration,
            ImmutableArray<PropertyDeclarationSyntax> declarations) {
        var sorted = declarations
            .Select((declaration, index) => (Declaration: declaration, group.Entries[index].SortOrder))
            .OrderBy(static entry => entry.SortOrder)
            .Select(static entry => entry.Declaration)
            .ToArray();
        var replacements = new Dictionary<PropertyDeclarationSyntax, PropertyDeclarationSyntax>();
        for(var index = 0; index < declarations.Length; index++) {
            var slot = declarations[index];
            var moved = sorted[index];
            var (slotSeparator, _) = SplitLeadingTrivia(slot.GetLeadingTrivia());
            var (_, movedContent) = SplitLeadingTrivia(moved.GetLeadingTrivia());
            replacements[slot] = moved.WithLeadingTrivia(slotSeparator.AddRange(movedContent));
        }

        var newTypeDeclaration = typeDeclaration.ReplaceNodes(declarations, (original, _) => replacements[original]);
        return root.ReplaceNode(typeDeclaration, newTypeDeclaration);
    }

    // Splits leading trivia into the blank lines before a member and the rest (indentation, comments, doc comments).
    private static (SyntaxTriviaList Separator, SyntaxTriviaList Content) SplitLeadingTrivia(SyntaxTriviaList trivia) {
        var separatorLength = 0;
        for(var index = 0; index < trivia.Count; index++) {
            if(trivia[index].IsKind(SyntaxKind.EndOfLineTrivia)) {
                separatorLength = index + 1;
            } else if(!trivia[index].IsKind(SyntaxKind.WhitespaceTrivia)) {
                break;
            }
        }

        return (
            SyntaxFactory.TriviaList(trivia.Take(separatorLength)),
            SyntaxFactory.TriviaList(trivia.Skip(separatorLength)));
    }
}
