using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(InvalidCompositionTargetCodeFixProvider)), Shared]
public sealed class InvalidCompositionTargetCodeFixProvider : CodeFixProvider {
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CodeFirstDiagnosticIds.InvalidCompositionTarget];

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

        // Find the composition attribute
        var attributeSyntax = node.FirstAncestorOrSelf<AttributeSyntax>();
        if(attributeSyntax is null) {
            return;
        }

        // Find the typeof argument to get the target type
        var typeofExpression = attributeSyntax.DescendantNodes()
            .OfType<TypeOfExpressionSyntax>()
            .FirstOrDefault();
        if(typeofExpression is null) {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken)
            .ConfigureAwait(false);
        if(semanticModel is null) {
            return;
        }

        var typeInfo = semanticModel.GetTypeInfo(typeofExpression.Type, context.CancellationToken);
        if(typeInfo.Type is not INamedTypeSymbol targetType) {
            return;
        }

        // Check if the target type has a source location we can modify
        var targetLocation = targetType.Locations.FirstOrDefault(static loc => loc.IsInSource);
        if(targetLocation is null) {
            return;
        }

        var typeName = targetType.Name;
        var alias = CodeFirstAnalyzerHelpers.ToAlias(typeName);

        context.RegisterCodeFix(
            CodeAction.Create(
                $"Add UCFDocument attribute to '{typeName}'",
                cancellationToken => AddDocumentAttributeToTargetAsync(
                    context.Document.Project.Solution, targetLocation, alias, typeName, cancellationToken),
                nameof(InvalidCompositionTargetCodeFixProvider)),
            diagnostic);
    }

    private static async Task<Solution> AddDocumentAttributeToTargetAsync(
            Solution solution,
            Location targetLocation,
            string alias,
            string name,
            CancellationToken cancellationToken) {
        var documentId = solution.GetDocumentId(targetLocation.SourceTree);
        if(documentId is null) {
            return solution;
        }

        var document = solution.GetDocument(documentId);
        if(document is null) {
            return solution;
        }

        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if(root is null) {
            return solution;
        }

        var targetNode = root.FindNode(targetLocation.SourceSpan);
        var typeDeclaration = targetNode.FirstAncestorOrSelf<TypeDeclarationSyntax>();
        if(typeDeclaration is null) {
            return solution;
        }

        var attributeArguments = SyntaxFactory.AttributeArgumentList(
            SyntaxFactory.SeparatedList(new[] {
                SyntaxFactory.AttributeArgument(
                    SyntaxFactory.LiteralExpression(
                        SyntaxKind.StringLiteralExpression,
                        SyntaxFactory.Literal(alias))),
                SyntaxFactory.AttributeArgument(
                    SyntaxFactory.LiteralExpression(
                        SyntaxKind.StringLiteralExpression,
                        SyntaxFactory.Literal(name)))
            }));

        var attribute = SyntaxFactory.Attribute(
            SyntaxFactory.ParseName("UCFDocument"),
            attributeArguments);

        var attributeList = SyntaxFactory.AttributeList(
            SyntaxFactory.SingletonSeparatedList(attribute))
            .WithTrailingTrivia(SyntaxFactory.ElasticCarriageReturnLineFeed);

        var leadingTrivia = typeDeclaration.GetLeadingTrivia();
        var newType = typeDeclaration
            .WithoutLeadingTrivia()
            .WithAttributeLists(typeDeclaration.AttributeLists.Insert(0, attributeList))
            .WithLeadingTrivia(leadingTrivia);

        var newRoot = root.ReplaceNode(typeDeclaration, newType);

        // Add using directive if needed
        if(newRoot is CompilationUnitSyntax compilationUnit) {
            const string requiredNamespace = "Shorthand.UmbracoCodeFirst.Attributes";
            if(!compilationUnit.Usings.Any(usingDirective =>
                usingDirective.Name?.ToString() == requiredNamespace)) {
                newRoot = compilationUnit.AddUsings(
                    SyntaxFactory.UsingDirective(
                        SyntaxFactory.ParseName(requiredNamespace)));
            }
        }

        return solution.WithDocumentSyntaxRoot(documentId, newRoot);
    }
}
