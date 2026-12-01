using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(PropertyOutsideDocumentTypeCodeFixProvider)), Shared]
public sealed class PropertyOutsideDocumentTypeCodeFixProvider : CodeFixProvider {
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CodeFirstDiagnosticIds.PropertyOutsideDocumentType];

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

        var propertyDeclaration = node as PropertyDeclarationSyntax
            ?? node.FirstAncestorOrSelf<PropertyDeclarationSyntax>();
        var containingType = propertyDeclaration?.Parent as TypeDeclarationSyntax;
        if(containingType is null) {
            return;
        }

        var typeName = containingType.Identifier.Text;
        var alias = CodeFirstAnalyzerHelpers.ToAlias(typeName);

        context.RegisterCodeFix(
            CodeAction.Create(
                $"Add UCFDocument attribute to '{typeName}'",
                cancellationToken => AddDocumentAttributeAsync(
                    context.Document, containingType, alias, typeName, cancellationToken),
                nameof(PropertyOutsideDocumentTypeCodeFixProvider)),
            diagnostic);
    }

    private static async Task<Document> AddDocumentAttributeAsync(
            Document document,
            TypeDeclarationSyntax containingType,
            string alias,
            string name,
            CancellationToken cancellationToken) {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if(root is null) {
            return document;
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

        var leadingTrivia = containingType.GetLeadingTrivia();
        var newType = containingType
            .WithoutLeadingTrivia()
            .WithAttributeLists(containingType.AttributeLists.Insert(0, attributeList))
            .WithLeadingTrivia(leadingTrivia);

        var newRoot = root.ReplaceNode(containingType, newType);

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

        return document.WithSyntaxRoot(newRoot);
    }
}
