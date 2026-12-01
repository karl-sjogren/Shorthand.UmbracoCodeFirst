using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

internal static class CodeFixHelpers {
    /// <summary>
    /// Converts a string to a valid PascalCase identifier by keeping only
    /// letters and digits, capitalizing after non-alphanumeric characters.
    /// </summary>
    public static string ToPascalIdentifier(string value, string fallback = "Generated") {
        var builder = new System.Text.StringBuilder();
        var capitalize = true;
        foreach(var character in value) {
            if(!char.IsLetterOrDigit(character)) {
                capitalize = true;
                continue;
            }

            if(capitalize) {
                builder.Append(char.ToUpperInvariant(character));
                capitalize = false;
            } else {
                builder.Append(character);
            }
        }

        return builder.Length == 0 ? fallback : builder.ToString();
    }

    /// <summary>
    /// Escapes special characters in a string for use in C# string literals.
    /// </summary>
    public static string EscapeStringLiteral(string value) {
        return value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\n", "\\n")
            .Replace("\r", "\\r")
            .Replace("\t", "\\t");
    }

    /// <summary>
    /// Applies an attribute refactoring by adding a new type declaration and
    /// replacing matching attributes with references to the new type.
    /// </summary>
    public static async Task<Document> ApplyAttributeRefactoringAsync(
            Document document,
            string generatedName,
            string generatedSource,
            TypeDeclarationSyntax containingType,
            ImmutableArray<AttributeSyntax> matchingAttributes,
            string requiredNamespace,
            CancellationToken cancellationToken) {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if(root is null) {
            return document;
        }

        var namespaceDeclaration = containingType
            .Ancestors()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .FirstOrDefault();
        var classDeclaration = SyntaxFactory.ParseMemberDeclaration(
            generatedSource.Replace("\r\n", "\n"));
        if(classDeclaration is null) {
            return document;
        }

        var namespaceAnnotation = new SyntaxAnnotation();
        var attributeAnnotation = new SyntaxAnnotation();
        var annotatedRoot = root.ReplaceNodes(
            matchingAttributes,
            (node, _) => node.WithAdditionalAnnotations(attributeAnnotation));
        if(namespaceDeclaration is null) {
            annotatedRoot = annotatedRoot.WithAdditionalAnnotations(namespaceAnnotation);
        } else {
            var currentNamespace = annotatedRoot.FindNode(namespaceDeclaration.Span)
                .FirstAncestorOrSelf<BaseNamespaceDeclarationSyntax>();
            if(currentNamespace is null) {
                return document;
            }

            annotatedRoot = annotatedRoot.ReplaceNode(
                currentNamespace,
                currentNamespace.WithAdditionalAnnotations(namespaceAnnotation));
        }

        var annotatedNamespace = annotatedRoot.GetAnnotatedNodes(namespaceAnnotation).FirstOrDefault();
        if(annotatedNamespace is BaseNamespaceDeclarationSyntax namespaceNode) {
            annotatedRoot = annotatedRoot.ReplaceNode(
                namespaceNode,
                namespaceNode.AddMembers(classDeclaration));
        } else if(annotatedNamespace is CompilationUnitSyntax compilationUnit) {
            annotatedRoot = compilationUnit.AddMembers(classDeclaration);
        } else {
            return document;
        }

        if(annotatedRoot is CompilationUnitSyntax compilationUnitWithUsings
            && !compilationUnitWithUsings.Usings.Any(usingDirective =>
                usingDirective.Name?.ToString() == requiredNamespace)) {
            annotatedRoot = compilationUnitWithUsings.AddUsings(
                SyntaxFactory.UsingDirective(
                    SyntaxFactory.ParseName(requiredNamespace)));
        }

        var attributesToReplace = annotatedRoot
            .GetAnnotatedNodes(attributeAnnotation)
            .OfType<AttributeSyntax>()
            .ToArray();
        annotatedRoot = annotatedRoot.ReplaceNodes(
            attributesToReplace,
            (attribute, _) => SyntaxFactory.Attribute(SyntaxFactory.ParseName(generatedName))
                .WithTriviaFrom(attribute));

        return document.WithSyntaxRoot(annotatedRoot);
    }
}
