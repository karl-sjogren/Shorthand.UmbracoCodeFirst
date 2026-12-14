using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

internal static class PropertySortOrderCodeFixHelpers {
    public const string RenumberTitle = "Set sort order to declaration order";

    /// <summary>Finds the sort order group of the property a diagnostic was reported on.</summary>
    public static async Task<PropertySortOrderGroup?> FindGroupAsync(Document document, Diagnostic diagnostic, CancellationToken cancellationToken) {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var property = root?.FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<PropertyDeclarationSyntax>();
        if(property is null) {
            return null;
        }

        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if(semanticModel?.GetDeclaredSymbol(property, cancellationToken) is not IPropertySymbol symbol) {
            return null;
        }

        return PropertySortOrderHelpers.FindGroup(symbol, semanticModel.Compilation, cancellationToken);
    }

    /// <summary>Gets whether every property of the group is declared in the document of <paramref name="root"/>.</summary>
    public static bool IsInDocument(PropertySortOrderGroup group, SyntaxNode root) =>
        group.Entries.All(entry => entry.Attribute.SyntaxTree == root.SyntaxTree);

    /// <summary>Sets SortOrder to 1, 2, 3 … on the properties of the group in declaration order.</summary>
    public static async Task<Document> RenumberAsync(Document document, PropertySortOrderGroup group, CancellationToken cancellationToken) {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if(root is null) {
            return document;
        }

        var sortOrders = group.Entries
            .Select(static (entry, index) => (entry.Attribute, SortOrder: index + 1))
            .ToDictionary(static entry => entry.Attribute, static entry => entry.SortOrder);
        var newRoot = root.ReplaceNodes(
            sortOrders.Keys,
            (original, _) => CodeFixHelpers.SetNamedArgument(
                original,
                PropertySortOrderHelpers.SortOrderArgumentName,
                SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression, SyntaxFactory.Literal(sortOrders[original]))));
        return document.WithSyntaxRoot(newRoot);
    }
}
