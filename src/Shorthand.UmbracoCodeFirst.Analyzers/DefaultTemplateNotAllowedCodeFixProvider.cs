using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(DefaultTemplateNotAllowedCodeFixProvider)), Shared]
public sealed class DefaultTemplateNotAllowedCodeFixProvider : CodeFixProvider {
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CodeFirstDiagnosticIds.DefaultTemplateNotAllowed];

    public override FixAllProvider? GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context) {
        var diagnostic = context.Diagnostics.FirstOrDefault();
        if(diagnostic is null) {
            return;
        }

        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken)
            .ConfigureAwait(false);
        var node = root?.FindNode(diagnostic.Location.SourceSpan);
        var attribute = node?.FirstAncestorOrSelf<AttributeSyntax>();
        if(attribute?.ArgumentList is null) {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken)
            .ConfigureAwait(false);
        if(semanticModel is null) {
            return;
        }

        var defaultTemplateAlias = GetDefaultTemplateAlias(attribute, semanticModel);
        if(defaultTemplateAlias is null) {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                $"Add '{defaultTemplateAlias}' to AllowedTemplateAliases",
                cancellationToken => AddToAllowedTemplatesAsync(
                    context.Document, attribute, defaultTemplateAlias, cancellationToken),
                nameof(DefaultTemplateNotAllowedCodeFixProvider)),
            diagnostic);
    }

    private static string? GetDefaultTemplateAlias(AttributeSyntax attribute, SemanticModel semanticModel) {
        var defaultArgument = attribute.ArgumentList?.Arguments
            .FirstOrDefault(arg => arg.NameEquals?.Name.Identifier.ValueText == "DefaultTemplateAlias");
        if(defaultArgument?.Expression is null) {
            return null;
        }

        var constantValue = semanticModel.GetConstantValue(defaultArgument.Expression);
        return constantValue.HasValue ? constantValue.Value as string : null;
    }

    private static async Task<Document> AddToAllowedTemplatesAsync(
            Document document,
            AttributeSyntax attribute,
            string defaultTemplateAlias,
            CancellationToken cancellationToken) {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if(root is null || attribute.ArgumentList is null) {
            return document;
        }

        var allowedArgument = attribute.ArgumentList.Arguments
            .FirstOrDefault(arg => arg.NameEquals?.Name.Identifier.ValueText == "AllowedTemplateAliases");

        AttributeSyntax newAttribute;
        if(allowedArgument is not null) {
            // Add to existing AllowedTemplateAliases array
            newAttribute = AddToExistingArray(attribute, allowedArgument, defaultTemplateAlias);
        } else {
            // Create new AllowedTemplateAliases argument
            newAttribute = AddNewAllowedTemplatesArgument(attribute, defaultTemplateAlias);
        }

        var newRoot = root.ReplaceNode(attribute, newAttribute);
        return document.WithSyntaxRoot(newRoot);
    }

    private static AttributeSyntax AddToExistingArray(
            AttributeSyntax attribute,
            AttributeArgumentSyntax allowedArgument,
            string defaultTemplateAlias) {
        if(allowedArgument.Expression is not ImplicitArrayCreationExpressionSyntax
            and not ArrayCreationExpressionSyntax
            and not CollectionExpressionSyntax) {
            return attribute;
        }

        var newElement = SyntaxFactory.LiteralExpression(
            SyntaxKind.StringLiteralExpression,
            SyntaxFactory.Literal(defaultTemplateAlias));

        ExpressionSyntax newExpression;
        if(allowedArgument.Expression is CollectionExpressionSyntax collection) {
            var newElements = collection.Elements.Add(
                SyntaxFactory.ExpressionElement(newElement));
            newExpression = collection.WithElements(newElements);
        } else if(allowedArgument.Expression is ImplicitArrayCreationExpressionSyntax implicitArray) {
            var newInitializer = implicitArray.Initializer.AddExpressions(newElement);
            newExpression = implicitArray.WithInitializer(newInitializer);
        } else if(allowedArgument.Expression is ArrayCreationExpressionSyntax arrayCreation
            && arrayCreation.Initializer is not null) {
            var newInitializer = arrayCreation.Initializer.AddExpressions(newElement);
            newExpression = arrayCreation.WithInitializer(newInitializer);
        } else {
            return attribute;
        }

        var newArgument = allowedArgument.WithExpression(newExpression);
        var newArguments = attribute.ArgumentList!.Arguments.Replace(allowedArgument, newArgument);
        return attribute.WithArgumentList(attribute.ArgumentList.WithArguments(newArguments));
    }

    private static AttributeSyntax AddNewAllowedTemplatesArgument(
            AttributeSyntax attribute,
            string defaultTemplateAlias) {
        var newElement = SyntaxFactory.LiteralExpression(
            SyntaxKind.StringLiteralExpression,
            SyntaxFactory.Literal(defaultTemplateAlias));

        var arrayExpression = SyntaxFactory.CollectionExpression(
            SyntaxFactory.SingletonSeparatedList<CollectionElementSyntax>(
                SyntaxFactory.ExpressionElement(newElement)));

        var newArgument = SyntaxFactory.AttributeArgument(
            SyntaxFactory.NameEquals("AllowedTemplateAliases"),
            null,
            arrayExpression);

        var newArguments = attribute.ArgumentList!.Arguments.Add(newArgument);
        return attribute.WithArgumentList(attribute.ArgumentList.WithArguments(newArguments));
    }
}
