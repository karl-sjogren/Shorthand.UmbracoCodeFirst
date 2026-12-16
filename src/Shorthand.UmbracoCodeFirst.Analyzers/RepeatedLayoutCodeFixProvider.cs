using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RepeatedLayoutCodeFixProvider)), Shared]
public sealed class RepeatedLayoutCodeFixProvider : CodeFixProvider {
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CodeFirstDiagnosticIds.DuplicateLayout];

    public override FixAllProvider? GetFixAllProvider() => null;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context) {
        var diagnostic = context.Diagnostics.FirstOrDefault();
        if(diagnostic is null) {
            return;
        }

        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken)
            .ConfigureAwait(false);
        var attribute = root?.FindNode(diagnostic.Location.SourceSpan)
            .FirstAncestorOrSelf<AttributeSyntax>();
        if(attribute is null) {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken)
            .ConfigureAwait(false);
        if(semanticModel is null || !TryGetLayoutInfo(semanticModel, attribute, out var layout)) {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                $"Create shared {layout.Kind} attribute",
                cancellationToken => ApplyFixAsync(context.Document, layout, cancellationToken),
                nameof(RepeatedLayoutCodeFixProvider)),
            diagnostic);
    }

    private static async Task<Document> ApplyFixAsync(
            Document document,
            LayoutInfo layout,
            CancellationToken cancellationToken) {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if(root is null) {
            return document;
        }

        var namespaceDeclaration = layout.ContainingType
            .Ancestors()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .FirstOrDefault();
        var classDeclaration = SyntaxFactory.ParseMemberDeclaration(
            layout.GeneratedSource.Replace("\r\n", "\n"));
        if(classDeclaration is null) {
            return document;
        }

        var namespaceAnnotation = new SyntaxAnnotation();
        var attributeAnnotation = new SyntaxAnnotation();
        var annotatedRoot = root.ReplaceNodes(
            layout.MatchingAttributes,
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
                usingDirective.Name?.ToString() == "Shorthand.UmbracoCodeFirst.Attributes")) {
            annotatedRoot = compilationUnitWithUsings.AddUsings(
                SyntaxFactory.UsingDirective(
                    SyntaxFactory.ParseName("Shorthand.UmbracoCodeFirst.Attributes")));
        }

        var attributesToReplace = annotatedRoot
            .GetAnnotatedNodes(attributeAnnotation)
            .OfType<AttributeSyntax>()
            .ToArray();
        annotatedRoot = annotatedRoot.ReplaceNodes(
            attributesToReplace,
            (attribute, _) => SyntaxFactory.Attribute(SyntaxFactory.ParseName(layout.GeneratedName))
                .WithTriviaFrom(attribute));

        return document.WithSyntaxRoot(annotatedRoot);
    }

    private static bool TryGetLayoutInfo(
            SemanticModel semanticModel,
            AttributeSyntax attribute,
            out LayoutInfo layout) {
        layout = null!;
        var attributeType = semanticModel.GetTypeInfo(attribute).Type as INamedTypeSymbol;
        if(attributeType is null) {
            return false;
        }

        var attributeName = attributeType.Name;
        if(attributeName is not ("UCFGroupAttribute" or "UCFTabAttribute")
            || attribute.ArgumentList is null
            || attribute.ArgumentList.Arguments.Any(static argument => argument.NameColon is not null)) {
            return false;
        }

        // Constructors are (name) and (name, sortOrder); Alias and SortOrder may also be named arguments.
        var arguments = attribute.ArgumentList.Arguments;
        var positionalArguments = arguments.Where(static argument => argument.NameEquals is null).ToArray();
        var namedArguments = arguments.Where(static argument => argument.NameEquals is not null).ToArray();
        if(positionalArguments.Length == 0
            || semanticModel.GetConstantValue(positionalArguments[0].Expression).Value is not string name) {
            return false;
        }

        var kind = attributeName == "UCFGroupAttribute" ? "group" : "tab";
        var generatedName = ToPascalIdentifier(name)
            + (kind == "group" ? "Group" : "Tab")
            + "Attribute";
        if(generatedName == "Attribute") {
            return false;
        }

        var containingType = attribute.FirstAncestorOrSelf<TypeDeclarationSyntax>();
        if(containingType is null) {
            return false;
        }

        var matchingAttributes = containingType
            .DescendantNodes()
            .OfType<AttributeSyntax>()
            .Where(candidate => IsMatchingLayout(semanticModel, candidate, attributeType, arguments))
            .ToImmutableArray();
        if(matchingAttributes.Length < 2) {
            return false;
        }

        var baseName = kind == "group" ? "UCFGroupAttribute" : "UCFTabAttribute";
        var constructorArguments = string.Join(
            ", ",
            positionalArguments.Select(static argument => argument.Expression.ToFullString().Trim()));
        var assignments = string.Concat(namedArguments.Select(static argument =>
            $"\n        {argument.NameEquals!.Name.Identifier.ValueText} = {argument.Expression.ToFullString().Trim()};"));
        var source = $$"""
            [global::System.AttributeUsage(global::System.AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
            public sealed class {{generatedName}} : {{baseName}} {
                public {{generatedName}}() : base({{constructorArguments}}) {{{assignments}}
                }
            }
            """;

        layout = new LayoutInfo(
            kind,
            generatedName,
            source,
            containingType,
            matchingAttributes);
        return true;
    }

    private static bool IsMatchingLayout(
            SemanticModel semanticModel,
            AttributeSyntax candidate,
            INamedTypeSymbol expectedType,
            SeparatedSyntaxList<AttributeArgumentSyntax> expectedArguments) {
        if(semanticModel.GetTypeInfo(candidate).Type is not INamedTypeSymbol candidateType
            || !SymbolEqualityComparer.Default.Equals(candidateType, expectedType)
            || candidate.ArgumentList is null
            || candidate.ArgumentList.Arguments.Count != expectedArguments.Count) {
            return false;
        }

        // Positional arguments must match in order; named arguments may be written in any order.
        var expectedPositional = expectedArguments.Where(static argument => argument.NameEquals is null).ToArray();
        var actualPositional = candidate.ArgumentList.Arguments.Where(static argument => argument.NameEquals is null).ToArray();
        if(expectedPositional.Length != actualPositional.Length) {
            return false;
        }

        for(var index = 0; index < expectedPositional.Length; index++) {
            if(!AreEquivalent(semanticModel, expectedPositional[index], actualPositional[index])) {
                return false;
            }
        }

        foreach(var expectedNamed in expectedArguments.Where(static argument => argument.NameEquals is not null)) {
            var actualNamed = candidate.ArgumentList.Arguments.FirstOrDefault(argument =>
                argument.NameEquals?.Name.Identifier.ValueText == expectedNamed.NameEquals!.Name.Identifier.ValueText);
            if(actualNamed is null || !AreEquivalent(semanticModel, expectedNamed, actualNamed)) {
                return false;
            }
        }

        return true;
    }

    private static bool AreEquivalent(
            SemanticModel semanticModel,
            AttributeArgumentSyntax expected,
            AttributeArgumentSyntax actual) {
        var expectedValue = semanticModel.GetConstantValue(expected.Expression);
        var actualValue = semanticModel.GetConstantValue(actual.Expression);
        return expectedValue.HasValue && actualValue.HasValue
            ? Equals(expectedValue.Value, actualValue.Value)
            : string.Equals(expected.Expression.ToString(), actual.Expression.ToString(), StringComparison.Ordinal);
    }

    private static string ToPascalIdentifier(string value) {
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

        return builder.Length == 0 ? "Layout" : builder.ToString();
    }

    private sealed class LayoutInfo {
        public string Kind { get; }
        public string GeneratedName { get; }
        public string GeneratedSource { get; }
        public TypeDeclarationSyntax ContainingType { get; }
        public ImmutableArray<AttributeSyntax> MatchingAttributes { get; }

        public LayoutInfo(
                string kind,
                string generatedName,
                string generatedSource,
                TypeDeclarationSyntax containingType,
                ImmutableArray<AttributeSyntax> matchingAttributes) {
            Kind = kind;
            GeneratedName = generatedName;
            GeneratedSource = generatedSource;
            ContainingType = containingType;
            MatchingAttributes = matchingAttributes;
        }
    }
}
